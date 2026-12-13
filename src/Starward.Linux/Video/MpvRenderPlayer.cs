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
    private readonly Action _requestFrame;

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

    private MpvRenderPlayer(Action requestFrame)
    {
        _requestFrame = requestFrame;
        // mpv 在初始化渲染后端时要解析 GL 入口点。桌面 GL 的符号在 libGL.so.1 里，直接给它即可。
        _getProcAddress = (context, name) => GlProcedureResolver.Resolve(name);
        _onUpdate = OnUpdate;
    }

    /// <summary>创建并初始化一个 mpv 实例；失败返回 null（日志已写）。</summary>
    public static MpvRenderPlayer? TryCreate(Action requestFrame)
    {
        var player = new MpvRenderPlayer(requestFrame);
        return player.CreateCore() ? player : null;
    }

    /// <summary>纹理尺寸（mpv 的渲染目标尺寸），未创建前为 0。</summary>
    public int Width => _width;

    public int Height => _height;

    private bool CreateCore()
    {
        _mpv = LibMpv.mpv_create();
        if (_mpv == IntPtr.Zero)
        {
            Logger.Warn("mpv: mpv_create returned null");
            return false;
        }

        // vo=libmpv 交给渲染 API；硬解交给驱动自己挑（NVIDIA 上是 nvdec，AMD/Intel 上是 vaapi）。
        SetOption("config", "no");
        SetOption("vo", "libmpv");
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
        int advancedControl = 1;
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

        if (_pendingSource is { } source)
        {
            _pendingSource = null;
            Load(source);
        }

        return true;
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

        LibGl.glGenTextures(1, out _texture);
        LibGl.glBindTexture(LibGl.Texture2D, _texture);
        LibGl.glTexImage2D(LibGl.Texture2D, 0, (int)LibGl.Rgba8, width, height, 0, LibGl.Rgba8, 0x1401 /* GL_UNSIGNED_BYTE */, IntPtr.Zero);

        LibGl.glGenFramebuffers(1, out _framebuffer);
        LibGl.glBindFramebuffer(LibGl.Framebuffer, _framebuffer);
        LibGl.glFramebufferTexture2D(LibGl.Framebuffer, LibGl.ColorAttachment0, LibGl.Texture2D, _texture, 0);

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
        if (_renderContext == IntPtr.Zero || _framebuffer == 0)
        {
            return;
        }

        var fbo = new Mpv.OpenGlFbo
        {
            Fbo = _framebuffer,
            Width = _width,
            Height = _height,
            InternalFormat = (int)LibGl.Rgba8,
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
            if (error < 0 && !_reportedFailure)
            {
                _reportedFailure = true;
                Logger.Warn($"mpv: render failed ({Describe(error)})");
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
    public SKImage? BorrowImage(GRContext context)
    {
        if (_texture == 0 || _width == 0 || _height == 0)
        {
            return null;
        }

        var info = new GRGlTextureInfo(LibGl.Texture2D, _texture, LibGl.Rgba8);
        using var backendTexture = new GRBackendTexture(_width, _height, mipmapped: false, info);
        return SKImage.FromAdoptedTexture(context, backendTexture, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
    }

    private void OnUpdate(IntPtr context)
    {
        // mpv 的线程调用；Invalidate 是线程安全的，但每帧只请求一次。
        _requestFrame();
    }

    private void ReleaseTarget()
    {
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

    public static nint Resolve(string name)
    {
        IntPtr library = LibraryHandle.Value;
        if (library != IntPtr.Zero && NativeLibrary.TryGetExport(library, name, out IntPtr address))
        {
            return address;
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
