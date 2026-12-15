// mpv 渲染回调解出的视频帧，直接以 GL 纹理的身份交给 Skia 绘制。
//
// 负责什么：libmpv 实例、渲染上下文、目标纹理/FBO 的生命周期，以及"这一帧要不要渲染"的判断。
// 不负责什么：XAML 元素、布局、把纹理画到画布上——那在 MpvVideoSurface。
// 何时更新：需要新的 mpv 选项、改为 Vulkan 输出、或要暴露播放状态（暂停/结束/尺寸）时。
//
// 线程模型：mpv_render_context_* 必须在**同一个线程**上调用，且该线程当时要有 GL 上下文为当前——
// 在这里就是 UI 线程的每一次 RenderOverride（Uno 的 Skia 后端在绘制时上下文是当前的）。

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace Starward.Linux.Video;

/// <summary>一个把视频渲染进调用方 GL 上下文里私有 FBO 的 mpv 播放器（零 CPU 拷贝）。</summary>
internal sealed class MpvRenderPlayer : IDisposable
{
    private readonly Mpv.GetProcAddressCallback _getProcAddress;
    private readonly Mpv.UpdateCallback _onUpdate;
    private Action? _requestFrame;

    // 进程里唯一的实例。mpv 句柄只能在 Uno 启动前创建，见 Prewarm。
    private static MpvRenderPlayer? _shared;

    /// <summary>进程里的播放器实例（视频壁纸只有一个），未预创建时为 null。</summary>
    public static MpvRenderPlayer? Shared => _shared;

    /// <summary>
    /// 在 Uno 初始化之前预创建 mpv 句柄。实测同一个进程里：启动阶段 <c>mpv_create()</c> 返回有效句柄，
    /// 而 Uno 起来之后（UI 线程回合、绘制回调、dispatcher 回调都一样）同一个调用恒返回 NULL，
    /// 所以句柄必须在这里建好，之后只换文件不重建。
    /// </summary>
    public static void Prewarm()
    {
        if (_shared is not null)
        {
            return;
        }

        _shared = TryCreate(null);
        Logger.Info(_shared is null
            ? "mpv: prewarm failed; the video background stays on the still image"
            : "mpv: prewarmed");
    }

    /// <summary>把"有新帧"的通知接到某个元素上。</summary>
    public void AttachFrameCallback(Action requestFrame) => _requestFrame = requestFrame;

    private IntPtr _mpv;
    private IntPtr _renderContext;
    private nint _getProcAddressPointer;

    // 帧纹理环形池：mpv 每次渲染写进下一槽，Skia 以非拥有方式包装该槽纹理。
    // 槽位要等若干新帧之后才回收/复用，期间仍在录制或呈现管线里的旧帧不会读到被覆盖的内容。
    private const int FrameRingSize = 4;

    private readonly FrameSlot?[] _slots = new FrameSlot?[FrameRingSize];
    private readonly List<(FrameSlot Slot, long RetireAt)> _retiredSlots = new();
    private int _nextSlot;
    private FrameSlot? _lastSlot;
    private long _frameSequence;

    private int _width;
    private int _height;

    private string? _pendingSource;
    private bool _disposed;
    private bool _reportedFailure;
    private bool _reportedRenderError;

    private MpvRenderPlayer(Action? requestFrame)
    {
        _requestFrame = requestFrame;
        // mpv 在初始化渲染后端时要解析 GL 入口点。桌面 GL 的符号在 libGL.so.1 里，直接给它即可。
        _getProcAddress = (context, name) => GlProcedureResolver.Resolve(name);
        _onUpdate = OnUpdate;
    }

    /// <summary>创建并初始化一个 mpv 实例；失败返回 null（日志已写）。</summary>
    public static MpvRenderPlayer? TryCreate(Action? requestFrame = null)
    {
        var player = new MpvRenderPlayer(requestFrame);
        return player.CreateCore() ? player : null;
    }

    /// <summary>纹理尺寸（mpv 的渲染目标尺寸），未创建前为 0。</summary>
    public int Width => _width;

    public int Height => _height;

    private bool CreateCore()
    {
        bool loaded = NativeLibrary.TryLoad("libmpv.so.2", out IntPtr library);
        Logger.Info($"mpv: library loaded={loaded} handle=0x{library:X} apiVersion=0x{LibMpv.mpv_client_api_version():X}");
        _mpv = LibMpv.mpv_create();
        Logger.Info($"mpv: mpv_create -> 0x{_mpv:X}");
        if (_mpv == IntPtr.Zero)
        {
            Logger.Warn("mpv: mpv_create returned null");
            return false;
        }

        // vo=libmpv 交给渲染 API；硬解交给驱动自己挑（NVIDIA 上是 nvdec，AMD/Intel 上是 vaapi）。
        SetOption("config", "no");
        SetOption("vo", "libmpv");
        // The host hands us a GLX context; let mpv's gpu context auto-detection prefer EGL and everything it does
        // afterwards lands in a different context (the FBO it is told about then reads as incomplete).
        SetOption("gpu-api", "opengl");
        SetOption("gpu-context", "x11");
        SetOption("hwdec", "auto");
        SetOption("ao", "null");
        SetOption("audio", "no");
        SetOption("loop-file", "inf");
        SetOption("keep-open", "no");
        SetOption("idle", "yes");
        SetOption("terminal", "no");
        SetOption("msg-level", "all=warn");
        // 直接渲染：解码器把画面直接解到 GPU 纹理里，省掉一帧一次的系统内存往返。
        SetOption("vd-lavc-dr", "yes");

        if (LibMpv.mpv_initialize(_mpv) < 0)
        {
            Logger.Warn("mpv: mpv_initialize failed");
            return false;
        }

        return true;
    }

    private void SetOption(string name, string value)
    {
        int error = LibMpv.mpv_set_option_string(_mpv, name, value);
        if (error < 0)
        {
            Logger.Warn($"mpv: option {name}={value} rejected ({Describe(error)})");
        }
    }

    /// <summary>
    /// 在当前 GL 上下文上建立 mpv 的渲染上下文。必须在 RenderOverride 里、上下文为当前时调用。
    /// </summary>
    public bool EnsureRenderContext()
    {
        if (_renderContext != IntPtr.Zero)
        {
            return true;
        }

        _getProcAddressPointer = Marshal.GetFunctionPointerForDelegate(_getProcAddress);

        var initParams = new Mpv.OpenGlInitParams
        {
            GetProcAddress = _getProcAddressPointer,
            GetProcAddressContext = IntPtr.Zero,
        };
        var apiType = Marshal.StringToCoTaskMemAnsi(Mpv.RenderApiTypeOpenGl);
        // 0 = 不开 advanced control：那条路径会让 mpv 在自己的调度里碰 GL，而本宿主只在 render 调用期间
        // 才把上下文绑定到线程，离开调用就没有当前上下文。
        int advancedControl = 0;
        var advancedControlPointer = Marshal.AllocHGlobal(sizeof(int));
        Marshal.WriteInt32(advancedControlPointer, advancedControl);

        var parameters = new Mpv.RenderParam[4];
        try
        {
            var initHandle = GCHandle.Alloc(initParams, GCHandleType.Pinned);
            try
            {
                parameters[0] = new Mpv.RenderParam { Type = Mpv.RenderParamApiType, Data = apiType };
                parameters[1] = new Mpv.RenderParam { Type = Mpv.RenderParamOpenGlInitParams, Data = initHandle.AddrOfPinnedObject() };
                parameters[2] = new Mpv.RenderParam { Type = Mpv.RenderParamAdvancedControl, Data = advancedControlPointer };
                parameters[3] = new Mpv.RenderParam { Type = Mpv.RenderParamInvalid, Data = IntPtr.Zero };

            // 建渲染上下文之前把上下文状态还原为 mpv 要求的默认值（此时上下文刚从 Skia 的 present 手里接过来），
            // 建完再原样还回去，不让 mpv 留下的默认状态骗过 Skia 的 GL 状态缓存。
            bool captured = MpvGlState.TryCapture(out var previousState);
            MpvGlState.ResetToDefaults();
            int error;
            try
            {
                error = LibMpv.mpv_render_context_create(out _renderContext, _mpv, parameters);
            }
            finally
            {
                if (captured)
                {
                    MpvGlState.Restore(previousState);
                }
            }
            if (error < 0 || _renderContext == IntPtr.Zero)
            {
                Logger.Warn($"mpv: render context creation failed ({Describe(error)})");
                return false;
            }
            }
            finally
            {
                initHandle.Free();
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(apiType);
            Marshal.FreeHGlobal(advancedControlPointer);
        }

        LibMpv.mpv_render_context_set_update_callback(_renderContext, _onUpdate, IntPtr.Zero);
        Logger.Info("mpv: render context ready");

        if (_pendingSource is { } source)
        {
            _pendingSource = null;
            Load(source);
        }

        return true;
    }

    /// <summary>停止播放当前文件（保留 mpv 实例与渲染上下文，句柄不能重建）。</summary>
    public void Stop()
    {
        _pendingSource = null;
        if (_mpv != IntPtr.Zero)
        {
            LibMpv.mpv_command_string(_mpv, "stop");
        }
    }


    /// <summary>暂停或继续（暂停时 mpv 不再产生新帧，渲染上下文保持有效）。</summary>
    public void SetPaused(bool paused)
    {
        if (_mpv == IntPtr.Zero)
        {
            return;
        }

        LibMpv.mpv_set_property_string(_mpv, "pause", paused ? "yes" : "no");
    }

    /// <summary>开始播放（可重复调用）。渲染上下文还没建好时先记住文件，建好后自动加载。</summary>
    public void Play(string file)
    {
        if (_renderContext == IntPtr.Zero)
        {
            _pendingSource = file;
            return;
        }

        Load(file);
    }

    private void Load(string file)
    {
        // loadfile 的路径参数用引号包住并转义内部的引号与反斜杠，避免路径里的空格被切成参数。
        string escaped = file.Replace("\\", "\\\\").Replace("\"", "\\\"");
        string command = $"loadfile \"{escaped}\" replace";
        int error = LibMpv.mpv_command_string(_mpv, command);
        if (error < 0)
        {
            Logger.Warn($"mpv: {command} failed ({Describe(error)})");
        }
        else
        {
            Logger.Info($"mpv: loaded {file}");
        }
    }

    /// <summary>
    /// 把尺寸调整到给定像素大小：重建整组环形槽（每槽一张 RGBA8 纹理 + FBO）。
    /// 旧槽不立刻删除——录制中的旧帧仍引用它们——而是放进退役队列，等 RingSize 个新帧之后回收。
    /// 必须在上下文为当前时调用。
    /// </summary>
    public void EnsureTarget(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (_width == width && _height == height && AllSlotsValid())
        {
            return;
        }

        RetireCurrentSlots();

        bool complete = true;
        for (int i = 0; i < FrameRingSize; i++)
        {
            _slots[i] = CreateSlot(width, height);
            FrameSlot slot = _slots[i]!;
            if (slot.Texture == 0 || slot.Framebuffer == 0)
            {
                complete = false;
                break;
            }
        }

        if (!complete)
        {
            // 首帧时 GL 上下文可能还没真正为当前（例如启动就落在视频页），这次创建的槽全作废，
            // 下一帧重试，不能把 0 号纹理/0 号 FBO 缓存下来。
            for (int i = 0; i < FrameRingSize; i++)
            {
                if (_slots[i] is { } broken)
                {
                    DeleteSlot(broken);
                    _slots[i] = null;
                }
            }
            _nextSlot = 0;
            _lastSlot = null;
            _width = 0;
            _height = 0;
            return;
        }

        _nextSlot = 0;
        _lastSlot = null;
        _width = width;
        _height = height;
    }

    private bool AllSlotsValid()
    {
        for (int i = 0; i < FrameRingSize; i++)
        {
            if (_slots[i] is not { Texture: > 0, Framebuffer: > 0 })
            {
                return false;
            }
        }
        return true;
    }

    private static FrameSlot CreateSlot(int width, int height)
    {
        var slot = new FrameSlot();
        LibGl.glGetIntegerv(LibGl.TextureBinding2D, out int previousTexture);
        LibGl.glGetIntegerv(LibGl.FramebufferBinding, out int previousFramebuffer);

        DrainGlErrors();
        LibGl.glGenTextures(1, out slot.Texture);
        int afterGenTexture = LibGl.glGetError();
        LibGl.glBindTexture(LibGl.Texture2D, slot.Texture);
        // internalformat 是 sized（GL_RGBA8），format 必须是 unsized 的 GL_RGBA —— 传成 RGBA8 会得到
        // GL_INVALID_ENUM，纹理建不出来，FBO 就一直是 INCOMPLETE_ATTACHMENT。
        LibGl.glTexImage2D(LibGl.Texture2D, 0, (int)LibGl.Rgba8, width, height, 0, LibGl.Rgba, LibGl.UnsignedByte, IntPtr.Zero);
        int afterTexImage = LibGl.glGetError();

        LibGl.glGenFramebuffers(1, out slot.Framebuffer);
        int afterGenFramebuffer = LibGl.glGetError();
        LibGl.glBindFramebuffer(LibGl.Framebuffer, slot.Framebuffer);
        LibGl.glFramebufferTexture2D(LibGl.Framebuffer, LibGl.ColorAttachment0, LibGl.Texture2D, slot.Texture, 0);
        int afterAttach = LibGl.glGetError();
        uint status = LibGl.glCheckFramebufferStatus(LibGl.Framebuffer);
        if (status != LibGl.FramebufferComplete)
        {
            Logger.Warn($"mpv: render target slot 0x{slot.Texture:X} is incomplete (status=0x{status:X}, gl errors {afterGenTexture:X}/{afterTexImage:X}/{afterGenFramebuffer:X}/{afterAttach:X})");
        }

        LibGl.glBindFramebuffer(LibGl.Framebuffer, previousFramebuffer);
        LibGl.glBindTexture(LibGl.Texture2D, (uint)previousTexture);
        if (slot.Texture != 0 && slot.Framebuffer != 0)
        {
            // 后端纹理包装对象要活到槽退役：SKImage 的懒实例化路径会读它，不能随 TakeFrameImage 立刻 Dispose。
            var info = new GRGlTextureInfo(LibGl.Texture2D, slot.Texture, LibGl.Rgba8);
            slot.BackendTexture = new GRBackendTexture(width, height, mipmapped: false, info);
        }
        return slot;
    }

    private void RetireCurrentSlots()
    {
        long retireAt = _frameSequence + FrameRingSize;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] is { } slot)
            {
                _retiredSlots.Add((slot, retireAt));
                _slots[i] = null;
            }
        }
    }

    private void CollectRetiredSlots()
    {
        for (int i = _retiredSlots.Count - 1; i >= 0; i--)
        {
            var (slot, retireAt) = _retiredSlots[i];
            if (_frameSequence < retireAt)
            {
                continue;
            }

            DeleteSlot(slot);
            _retiredSlots.RemoveAt(i);
        }
    }

    private static void DeleteSlot(FrameSlot slot)
    {
        slot.Image?.Dispose();
        slot.Image = null;
        slot.BackendTexture?.Dispose();
        slot.BackendTexture = null;
        if (slot.Framebuffer != 0)
        {
            int framebuffer = slot.Framebuffer;
            LibGl.glDeleteFramebuffers(1, ref framebuffer);
            slot.Framebuffer = 0;
        }

        if (slot.Texture != 0)
        {
            uint texture = slot.Texture;
            LibGl.glDeleteTextures(1, ref texture);
            slot.Texture = 0;
        }
    }

    /// <summary>mpv 是否有新帧等着渲染（必须在渲染线程调用）。</summary>
    public bool HasPendingFrame()
    {
        if (_renderContext == IntPtr.Zero)
        {
            return false;
        }

        return (LibMpv.mpv_render_context_update(_renderContext) & Mpv.RenderUpdateFrame) != 0;
    }

    /// <summary>把当前帧渲染进指定槽的 FBO（必须在上下文为当前时调用）。</summary>
    private void RenderFrame(FrameSlot slot)
    {
        if (_renderContext == IntPtr.Zero || slot.Framebuffer == 0)
        {
            return;
        }

        // mpv render API 要求每次调用时上下文处于标准默认状态，而共享同一上下文的 Skia 刚用过它。
        // 先把 Skia 的状态记下来，mpv 用完再原样还回去——否则 mpv 留下的默认状态（program/纹理/FBO/混合）
        // 会让 Skia 的状态缓存以为自己还绑着东西，后续绘制打到错误目标或混合错误，表现为整窗透明闪烁。
        bool captured = MpvGlState.TryCapture(out var previousState);
        MpvGlState.ResetToDefaults();
        // mpv 把「调用前就存在的 GL 错误」当成自己的失败，看到就禁用对应特性，所以进它之前先清队列。
        DrainGlErrors();

        var fbo = new Mpv.OpenGlFbo
        {
            Fbo = slot.Framebuffer,
            Width = _width,
            Height = _height,
            // 0 = let mpv pick; forcing GL_RGBA8 made mpv report INVALID_FRAMEBUFFER_OPERATION on its own passes.
            InternalFormat = 0,
        };
        int flipY = 1;
        // 不让 mpv 在渲染里按显示时钟阻塞：壁纸不需要精确的 A/V 同步，UI 线程不能被它按住。
        int blockForTargetTime = 0;

        var parameters = new Mpv.RenderParam[4];
        var fboHandle = GCHandle.Alloc(fbo, GCHandleType.Pinned);
        var flipHandle = GCHandle.Alloc(flipY, GCHandleType.Pinned);
        var blockHandle = GCHandle.Alloc(blockForTargetTime, GCHandleType.Pinned);
        try
        {
            parameters[0] = new Mpv.RenderParam { Type = Mpv.RenderParamOpenGlFbo, Data = fboHandle.AddrOfPinnedObject() };
            parameters[1] = new Mpv.RenderParam { Type = Mpv.RenderParamFlipY, Data = flipHandle.AddrOfPinnedObject() };
            parameters[2] = new Mpv.RenderParam { Type = Mpv.RenderParamBlockForTargetTime, Data = blockHandle.AddrOfPinnedObject() };
            parameters[3] = new Mpv.RenderParam { Type = Mpv.RenderParamInvalid, Data = IntPtr.Zero };

            int error = LibMpv.mpv_render_context_render(_renderContext, parameters);
            if (error < 0 && !_reportedRenderError)
            {
                _reportedRenderError = true;
                Logger.Warn($"mpv: rendering a frame failed ({Describe(error)})");
            }
        }
        finally
        {
            fboHandle.Free();
            flipHandle.Free();
            blockHandle.Free();
            if (captured)
            {
                MpvGlState.Restore(previousState);
            }
        }

        LibMpv.mpv_render_context_report_swap(_renderContext);
    }

    /// <summary>清空 GL 错误队列（mpv 会把遗留错误算到自己头上）。</summary>
    private static void DrainGlErrors()
    {
        for (int i = 0; i < 32 && LibGl.glGetError() != 0; i++)
        {
        }
    }

    /// <summary>
    /// 渲染 mpv 的当前帧到环形池的下一槽，返回一张以非拥有方式包装该槽纹理的 SKImage。
    /// 纹理由本对象持有：Skia 丢弃 image 时不会删除 GL 纹理；槽位只在经过 RingSize 帧后才复用或回收。
    /// </summary>
    /// <remarks>
    /// 每次调用都新建一张非拥有的 image 包装：不能把同一个 SKImage 反复交给 Skia，否则采样结果会卡在
    /// 第一次（旧的真机症状：画面停在透明/底色）。本次仍然零 CPU 拷贝、零逐帧 glGenTextures/glBlitFramebuffer。
    /// </remarks>
    public SKImage? TakeFrameImage(GRContext context)
    {
        if (_renderContext == IntPtr.Zero || _width == 0 || _height == 0)
        {
            return null;
        }

        FrameSlot? slot = _slots[_nextSlot];
        if (slot is null)
        {
            return null;
        }

        _frameSequence++;
        CollectRetiredSlots();

        _nextSlot = (_nextSlot + 1) % FrameRingSize;
        _lastSlot = slot;
        // 上一张图随槽位一起退场：先显式释放托管包装（在 UI 线程），不留给终结器线程去碰
        // 属于这个 GRContext 的资源缓存。
        slot.Image?.Dispose();
        slot.Image = null;
        RenderFrame(slot);

        GRBackendTexture? backendTexture = slot.BackendTexture;
        if (backendTexture is null)
        {
            return null;
        }
        SKImage? image = SKImage.FromTexture(context, backendTexture, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888, SKAlphaType.Opaque);
        slot.Image = image;
        if (image is null)
        {
            if (!_reportedFailure)
            {
                _reportedFailure = true;
                Logger.Warn($"mpv: SKImage.FromTexture returned null (slot texture=0x{slot.Texture:X} size={_width}x{_height})");
            }
        }

        return image;
    }

    private sealed class FrameSlot
    {
        public uint Texture;
        public int Framebuffer;
        public GRBackendTexture? BackendTexture;
        public SKImage? Image;
    }

    private void OnUpdate(IntPtr context)
    {
        // mpv 的线程调用；Invalidate 是线程安全的，但每帧只请求一次。
        _requestFrame?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_renderContext != IntPtr.Zero)
        {
            LibMpv.mpv_render_context_set_update_callback(_renderContext, null!, IntPtr.Zero);
            LibMpv.mpv_render_context_free(_renderContext);
            _renderContext = IntPtr.Zero;
        }

        if (_mpv != IntPtr.Zero)
        {
            LibMpv.mpv_terminate_destroy(_mpv);
            _mpv = IntPtr.Zero;
        }

        // 槽纹理与 FBO 属于视频卡上的那个上下文，只能在上下文为当前时删。这里不删也没关系：上下文随窗口
        // 一起销毁，驱动会回收；但若以后换成可重建上下文的形态，需要在这里补一次带上下文的清理。
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = null;
        }

        _retiredSlots.Clear();
        _lastSlot = null;
        _width = 0;
        _height = 0;
    }

    private static string Describe(int error)
    {
        try
        {
            IntPtr text = LibMpv.mpv_error_string(error);
            return text == IntPtr.Zero ? error.ToString() : Marshal.PtrToStringAnsi(text) ?? error.ToString();
        }
        catch
        {
            return error.ToString();
        }
    }
}

/// <summary>GL 入口点解析：mpv 需要一个 <c>get_proc_address</c>，桌面 GL 的符号都在 libGL 里。</summary>
internal static class GlProcedureResolver
{
    private const string Library = "libGL.so.1";

    private static readonly Lazy<IntPtr> LibraryHandle = new(() =>
        NativeLibrary.TryLoad(Library, out IntPtr handle) ? handle : IntPtr.Zero);

    private static int _resolveLogs;

    public static nint Resolve(string name)
    {
        if (System.Threading.Interlocked.Increment(ref _resolveLogs) <= 6)
        {
        }

        // glXGetProcAddress first: under libglvnd a dlsym'ed symbol for anything beyond GL 1.x can be a dispatch stub
        // that does nothing in this context (glCheckFramebufferStatus returned 0, which made mpv declare the FBO
        // incomplete and drop to "dumb mode").
        byte[] utf8Name = System.Text.Encoding.ASCII.GetBytes(name + "\0");
        IntPtr address = LibGl.glXGetProcAddress(utf8Name);
        if (address != IntPtr.Zero)
        {
            return address;
        }

        IntPtr library = LibraryHandle.Value;
        if (library != IntPtr.Zero && NativeLibrary.TryGetExport(library, name, out IntPtr fallback))
        {
            return fallback;
        }

        return IntPtr.Zero;
    }
}

/// <summary>日志出口，保持在视频目录内自足，避免反向依赖平台层的初始化顺序。</summary>
internal static class Logger
{
    public static void Warn(string message) => Starward.Linux.Logger.Warn(message);

    public static void Info(string message) => Starward.Linux.Logger.Info(message);
}
