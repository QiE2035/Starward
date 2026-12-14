// mpv 渲染回调解出的视频帧，直接以 GL 纹理的身份交给 Skia 绘制。
//
// 负责什么：libmpv 实例、渲染上下文、目标纹理/FBO 的生命周期，以及"这一帧要不要渲染"的判断。
// 不负责什么：XAML 元素、布局、把纹理画到画布上——那在 MpvVideoSurface。
// 何时更新：需要新的 mpv 选项、改为 Vulkan 输出、或要暴露播放状态（暂停/结束/尺寸）时。
//
// 线程模型：mpv_render_context_* 必须在**同一个线程**上调用，且该线程当时要有 GL 上下文为当前——
// 在这里就是 UI 线程的每一次 RenderOverride（Uno 的 Skia 后端在绘制时上下文是当前的）。

using System;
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

    private uint _texture;
    private int _framebuffer;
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

            int error = LibMpv.mpv_render_context_create(out _renderContext, _mpv, parameters);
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

    /// <summary>把尺寸调整到给定像素大小，必要时重建纹理与 FBO（必须在上下文为当前时调用）。</summary>
    public void EnsureTarget(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (_texture != 0 && width == _width && height == _height)
        {
            return;
        }

        ReleaseTarget();

        LibGl.glGetIntegerv(LibGl.TextureBinding2D, out int previousTexture);
        LibGl.glGetIntegerv(LibGl.FramebufferBinding, out int previousFramebuffer);

        DrainGlErrors();
        LibGl.glGenTextures(1, out _texture);
        int afterGenTexture = LibGl.glGetError();
        LibGl.glBindTexture(LibGl.Texture2D, _texture);
        // internalformat 是 sized（GL_RGBA8），format 必须是 unsized 的 GL_RGBA —— 传成 RGBA8 会得到
        // GL_INVALID_ENUM，纹理建不出来，FBO 就一直是 INCOMPLETE_ATTACHMENT。
        LibGl.glTexImage2D(LibGl.Texture2D, 0, (int)LibGl.Rgba8, width, height, 0, LibGl.Rgba, LibGl.UnsignedByte, IntPtr.Zero);
        int afterTexImage = LibGl.glGetError();

        LibGl.glGenFramebuffers(1, out _framebuffer);
        int afterGenFramebuffer = LibGl.glGetError();
        LibGl.glBindFramebuffer(LibGl.Framebuffer, _framebuffer);
        LibGl.glFramebufferTexture2D(LibGl.Framebuffer, LibGl.ColorAttachment0, LibGl.Texture2D, _texture, 0);
        int afterAttach = LibGl.glGetError();
        uint status = LibGl.glCheckFramebufferStatus(LibGl.Framebuffer);
        if (status != LibGl.FramebufferComplete)
        {
            Logger.Warn($"mpv: the render target is incomplete (status=0x{status:X}, gl errors {afterGenTexture:X}/{afterTexImage:X}/{afterGenFramebuffer:X}/{afterAttach:X})");
        }

        LibGl.glBindFramebuffer(LibGl.Framebuffer, previousFramebuffer);
        LibGl.glBindTexture(LibGl.Texture2D, (uint)previousTexture);

        _width = width;
        _height = height;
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

    /// <summary>把当前帧渲染进私有 FBO（必须在上下文为当前时调用）。</summary>
    public void RenderFrame()
    {
        // mpv 把「调用前就存在的 GL 错误」当成自己的失败，看到就禁用对应特性，所以进它之前先清队列。
        DrainGlErrors();

        if (_renderContext == IntPtr.Zero || _framebuffer == 0)
        {
            return;
        }

        var fbo = new Mpv.OpenGlFbo
        {
            Fbo = _framebuffer,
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
        }

        LibMpv.mpv_render_context_report_swap(_renderContext);
    }

    /// <summary>把当前纹理借给 Skia 作为一张图像（不拷贝；调用方负责 Dispose 返回的图）。</summary>
    /// <summary>当前借出的 GL 纹理名（诊断用）。</summary>
    public uint TextureId => _texture;

    /// <summary>诊断用：按 mpv 的同一条解析路径取函数指针。</summary>
    public static IntPtr ResolveForDiagnostics(string name) => GlProcedureResolver.Resolve(name);

    /// <summary>清空 GL 错误队列（mpv 会把遗留错误算到自己头上）。</summary>
    private static void DrainGlErrors()
    {
        for (int i = 0; i < 32 && LibGl.glGetError() != 0; i++)
        {
        }
    }

    /// <summary>目标 FBO 名（诊断用）。</summary>
    public int FramebufferId => _framebuffer;

    /// <summary>读目标纹理中心像素（诊断用：确认 mpv 真的把画面画进了这块纹理）。</summary>
    /// <summary>诊断：在默认帧缓冲上 clear 成洋红再读回，判断本进程直连 libGL 的调用到底生不生效。</summary>
    public (uint Pixel, int Error) ProbeDefaultFramebuffer()
    {
        LibGl.glBindFramebuffer(LibGl.Framebuffer, 0);
        LibGl.glClearColor(1f, 0f, 1f, 1f);
        LibGl.glClear(LibGl.ColorBufferBit);
        byte[] pixel = new byte[4];
        LibGl.glReadBuffer(LibGl.Back);
        LibGl.glReadPixels(_width / 2, _height / 2, 1, 1, LibGl.Rgba, LibGl.UnsignedByte, pixel);
        int error = LibGl.glGetError();
        return (BitConverter.ToUInt32(pixel, 0), error);
    }

    public (byte R, byte G, byte B, byte A) ReadCenterPixel(bool verifyReadback = false)
    {
        if (_framebuffer == 0 || _width == 0 || _height == 0)
        {
            return (0, 0, 0, 0);
        }

        int previous = 0;
        LibGl.glGetIntegerv(LibGl.FramebufferBinding, out previous);
        LibGl.glBindFramebuffer(LibGl.Framebuffer, (int)_framebuffer);
        LibGl.glDisable(LibGl.ScissorTest);
        LibGl.glColorMask(1, 1, 1, 1);
        LibGl.glReadBuffer(LibGl.ColorAttachment0Enum);

        if (verifyReadback)
        {
            // Paint the target magenta first: if the readback below comes back magenta the read path works and an
            // empty result means mpv never wrote into this texture.
            LibGl.glClearColor(1f, 0f, 1f, 1f);
            LibGl.glClear(LibGl.ColorBufferBit);
        }

        byte[] pixel = new byte[4];
        LibGl.glReadPixels(_width / 2, _height / 2, 1, 1, LibGl.Rgba, LibGl.UnsignedByte, pixel);
        LibGl.glBindFramebuffer(LibGl.Framebuffer, previous);
        return (pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    /// <summary>把当前帧交给 Skia：blit 进一张全新的纹理，再由调用方画进画布。</summary>
    /// <remarks>
    /// 不能反复 adopted 同一张纹理——Skia 会按纹理把采样结果缓存住，画面就停在第一次采样那一刻
    /// （真机表现：mpv 已经 60 fps 在渲染，屏幕却一直停在透明 / 页面底色，过几十秒某次重建纹理才突然出画）。
    /// 这里每帧新建一张纹理做 GPU→GPU blit，仍然没有 CPU 往返；纹理随图像释放由 Skia 删除。
    /// 释放必须延迟若干帧：Skia 的绘制是排队的，上一帧的图像在我们开始下一帧时可能还在队列里被采样，
    /// 当场 Dispose 会把纹理删掉，合成器读到已释放的纹理——真机表现是**整个窗口闪烁/抽搐**（不只是壁纸）。
    /// </remarks>
    public SKImage? TakeFrameImage(GRContext context)
    {
        if (_texture == 0 || _framebuffer == 0 || _width == 0 || _height == 0)
        {
            return null;
        }

        // 没有新帧就复用上一张：mpv 只在解码出帧时才写目标纹理，别的时候目标里是上一次的内容甚至半写状态，
        // 每次重绘都 blit 一遍会读到中间态（真机症状：壁纸一阵有一阵没有、画面像抽搐）。
        RenderFrame();

        uint texture = 0;
        LibGl.glGenTextures(1, out texture);
        int previousFramebuffer = 0;
        int previousTexture = 0;
        LibGl.glGetIntegerv(LibGl.FramebufferBinding, out previousFramebuffer);
        LibGl.glGetIntegerv(LibGl.TextureBinding2D, out previousTexture);

        try
        {
            LibGl.glBindTexture(LibGl.Texture2D, texture);
            LibGl.glTexImage2D(LibGl.Texture2D, 0, (int)LibGl.Rgba8, _width, _height, 0, LibGl.Rgba, LibGl.UnsignedByte, IntPtr.Zero);

            // 目标 FBO 复用：每帧只新建纹理，FBO 跟着尺寸走（每帧 gen/delete 一个 FBO 是白花的驱动开销）。
            if (_blitFramebuffer == 0 || _blitSize != (_width, _height))
            {
                if (_blitFramebuffer != 0)
                {
                    int stale = _blitFramebuffer;
                    LibGl.glDeleteFramebuffers(1, ref stale);
                }
                LibGl.glGenFramebuffers(1, out _blitFramebuffer);
                _blitSize = (_width, _height);
            }

            LibGl.glBindFramebuffer(LibGl.Framebuffer, _blitFramebuffer);
            LibGl.glFramebufferTexture2D(LibGl.Framebuffer, LibGl.ColorAttachment0, LibGl.Texture2D, texture, 0);

            LibGl.glBindFramebuffer(LibGl.ReadFramebuffer, _framebuffer);
            LibGl.glBindFramebuffer(LibGl.DrawFramebuffer, _blitFramebuffer);
            LibGl.glBlitFramebuffer(0, 0, _width, _height, 0, 0, _width, _height, LibGl.ColorBufferBit, LibGl.LinearFilter);
        }
        finally
        {
            LibGl.glBindFramebuffer(LibGl.Framebuffer, previousFramebuffer);
            LibGl.glBindTexture(LibGl.Texture2D, (uint)previousTexture);
        }

        var info = new GRGlTextureInfo(LibGl.Texture2D, texture, LibGl.Rgba8);
        using var backendTexture = new GRBackendTexture(_width, _height, mipmapped: false, info);
        SKImage? image = SKImage.FromAdoptedTexture(context, backendTexture, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888, SKAlphaType.Opaque);
        if (image is null)
        {
            LibGl.glDeleteTextures(1, ref texture);
            return null;
        }

        _lastImage = image;
        _inFlight.Enqueue(image);
        while (_inFlight.Count > InFlightFrames)
        {
            _inFlight.Dequeue().Dispose();
        }

        return image;
    }

    /// <summary>画面上最多同时留几张图像；多留几帧是为了不删掉 Skia 队列里还没采样完的纹理。</summary>
    private const int InFlightFrames = 48;

    private readonly Queue<SKImage> _inFlight = new();

    private SKImage? _lastImage;


    private int _blitFramebuffer;

    private (int Width, int Height) _blitSize;

    private void OnUpdate(IntPtr context)
    {
        // mpv 的线程调用；Invalidate 是线程安全的，但每帧只请求一次。
        _requestFrame?.Invoke();
    }

    private void ReleaseTarget()
    {
        _lastImage = null;
        while (_inFlight.Count > 0)
        {
            _inFlight.Dequeue().Dispose();
        }

        if (_framebuffer != 0)
        {
            int framebuffer = _framebuffer;
            LibGl.glDeleteFramebuffers(1, ref framebuffer);
            _framebuffer = 0;
        }

        if (_texture != 0)
        {
            uint texture = _texture;
            LibGl.glDeleteTextures(1, ref texture);
            _texture = 0;
        }

        _width = 0;
        _height = 0;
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

        // 纹理与 FBO 属于视频卡上的那个上下文，只能在上下文为当前时删。这里不删也没关系：上下文随窗口
        // 一起销毁，驱动会回收；但若以后换成可重建上下文的形态，需要在这里补一次带上下文的清理。
        _texture = 0;
        _framebuffer = 0;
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
