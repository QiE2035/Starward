// libmpv 与 GL 的最小 P/Invoke 面。
//
// 负责什么：声明本库用到的 libmpv 渲染 API（client.h + render_gl.h）与几个 GL 入口，以及它们的数据结构。
// 不负责什么：播放状态、纹理/FBO 生命周期、与 XAML 的对接——那些在 MpvVideoSurface 里。
// 何时更新：升级 libmpv 或需要新的 mpv 选项/渲染参数时。常量值取自本机 /usr/include/mpv/render.h（mpv 0.42）。

using System;
using System.Runtime.InteropServices;

namespace Starward.Linux.Video;

/// <summary>libmpv 渲染 API 的枚举值与结构体（与 mpv/render.h 一一对应）。</summary>
internal static class Mpv
{
    /// <summary>渲染后端标识，<c>MPV_RENDER_API_TYPE_OPENGL</c> 的字面值。</summary>
    public const string RenderApiTypeOpenGl = "opengl";

    // mpv_render_param_type
    public const int RenderParamInvalid = 0;
    public const int RenderParamApiType = 1;
    public const int RenderParamOpenGlInitParams = 2;
    public const int RenderParamOpenGlFbo = 3;
    public const int RenderParamFlipY = 4;
    public const int RenderParamAdvancedControl = 10;
    public const int RenderParamBlockForTargetTime = 12;
    public const int RenderParamSkipRendering = 13;

    // mpv_render_update_flag
    public const ulong RenderUpdateFrame = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct RenderParam
    {
        public int Type;
        public IntPtr Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct OpenGlInitParams
    {
        /// <summary>函数指针：<c>void *(*get_proc_address)(void *ctx, const char *name)</c>。</summary>
        public IntPtr GetProcAddress;
        public IntPtr GetProcAddressContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct OpenGlFbo
    {
        public int Fbo;
        public int Width;
        public int Height;
        public int InternalFormat;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate IntPtr GetProcAddressCallback(IntPtr context, string name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void UpdateCallback(IntPtr context);
}

/// <summary>libmpv 的入口点。库名带 soname，Arch 的 <c>mpv</c> 包提供 <c>libmpv.so.2</c>。</summary>
internal static class LibMpv
{
    private const string Library = "libmpv.so.2";

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern ulong mpv_client_api_version();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_create();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_initialize(IntPtr handle);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int mpv_set_option_string(IntPtr handle, string name, string value);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int mpv_command_string(IntPtr handle, string command);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int mpv_set_property_string(IntPtr handle, string name, string value);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_wait_event(IntPtr handle, double timeout);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_terminate_destroy(IntPtr handle);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int mpv_request_log_messages(IntPtr handle, string minLevel);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_error_string(int error);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_render_context_create(out IntPtr context, IntPtr handle, [In] Mpv.RenderParam[] parameters);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_render_context_set_update_callback(IntPtr context, Mpv.UpdateCallback callback, IntPtr data);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern ulong mpv_render_context_update(IntPtr context);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_render_context_render(IntPtr context, [In] Mpv.RenderParam[] parameters);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_render_context_report_swap(IntPtr context);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_render_context_free(IntPtr context);
}

/// <summary>桌面 GL 的入口点。只用核心 FBO/纹理函数，桌面 GL 1.5/3.0 起即存在。</summary>
internal static class LibGl
{
    private const string Library = "libGL.so.1";

    public const uint Texture2D = 0x0DE1;
    public const uint Rgba8 = 0x8058;
    public const uint Framebuffer = 0x8D40;
    public const uint ColorAttachment0 = 0x8CE0;
    public const uint FramebufferBinding = 0x8CA6;
    public const uint TextureBinding2D = 0x8069;
    public const uint Version = 0x1F02;
    public const uint Rgba = 0x1908;
    public const uint UnsignedByte = 0x1401;

    public const uint FramebufferComplete = 0x8CD5;

    public const uint ColorBufferBit = 0x4000;

    public const uint ReadFramebuffer = 0x8CA8;

    public const uint DrawFramebuffer = 0x8CA9;

    public const uint LinearFilter = 0x2601;

    public const int Back = 0x0405;

    [DllImport(Library, EntryPoint = "glClearColor")]
    public static extern void glClearColor(float red, float green, float blue, float alpha);

    public const uint ScissorTest = 0x0C11;
    public const uint ColorAttachment0Enum = 0x8CE0;

    [DllImport(Library, EntryPoint = "glDisable")]
    public static extern void glDisable(uint cap);

    [DllImport(Library, EntryPoint = "glColorMask")]
    public static extern void glColorMask(byte red, byte green, byte blue, byte alpha);

    [DllImport(Library, EntryPoint = "glReadBuffer")]
    public static extern void glReadBuffer(uint mode);

    [DllImport(Library, EntryPoint = "glClear")]
    public static extern void glClear(uint mask);

    [DllImport(Library, EntryPoint = "glCheckFramebufferStatus")]
    public static extern uint glCheckFramebufferStatus(uint target);

    [DllImport(Library, EntryPoint = "glReadPixels")]
    public static extern void glReadPixels(int x, int y, int width, int height, uint format, uint type, [In, Out] byte[] pixels);

    [DllImport(Library, EntryPoint = "glGetTexImage")]
    public static extern void glGetTexImage(uint target, int level, uint format, uint type, byte[] pixels);

    [DllImport("libGL.so.1", EntryPoint = "glXGetCurrentContext")]
    public static extern IntPtr glXGetCurrentContext();

    [DllImport("libGL.so.1", EntryPoint = "glXGetCurrentDrawable")]
    public static extern IntPtr glXGetCurrentDrawable();

    [DllImport(Library, EntryPoint = "glGetString")]
    public static extern IntPtr glGetString(uint name);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glGenTextures(int count, out uint textures);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glDeleteTextures(int count, ref uint textures);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glBindTexture(uint target, uint texture);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glTexImage2D(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glGenFramebuffers(int count, out int framebuffers);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glDeleteFramebuffers(int count, ref int framebuffers);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glBindFramebuffer(uint target, int framebuffer);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glFramebufferTexture2D(uint target, uint attachment, uint textureTarget, uint texture, int level);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glBlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glGetIntegerv(uint name, out int value);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int glGetError();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern byte glIsFramebuffer(int framebuffer);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern byte glIsEnabled(uint capability);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glEnable(uint capability);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glUseProgram(uint program);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glBindVertexArray(uint array);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glActiveTexture(uint texture);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glViewport(int x, int y, int width, int height);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glScissor(int x, int y, int width, int height);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void glGetIntegerv(uint name, [In, Out] int[] values);

    [DllImport(Library, EntryPoint = "glXGetProcAddress")]
    public static extern IntPtr glXGetProcAddress(byte[] name);
}
