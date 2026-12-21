// Linux entry point for the Starward application.
//
// Responsible for: preparing the process before Uno starts (codec library names, the WebKit renderer
//                  workaround) and running the Uno/Skia host on X11.
// Not responsible for: application state, services or UI; those belong to the Starward app itself.
// Update when: Uno changes its host builder API, or another pre-start requirement appears.

using System;
using Starward.Linux.Codec;
using Starward.Linux.Interop;
using Starward.Linux.Platform;
using Uno.UI.Hosting;

namespace Starward.Linux.Hosting;

public static class LinuxEntryPoint
{
    /// <summary>
    /// Runs the application on the Uno Skia/X11 host. Called from the application's entry point, which passes
    /// the application object factory because this library cannot reference the application assembly.
    /// </summary>
    public static void Run(string[] args, Func<Microsoft.UI.Xaml.Application> appFactory)
    {
        // Starward.Codec is a Windows-targeted assembly whose DllImports name the Windows libraries;
        // map them onto the system libjxl/libavif/lcms2/uhdr before anything decodes an image.
        CodecNativeLibraries.Register();

        // Must run before Uno's host starts: WebKit reads this at initialisation.
        WebViewEnvironment.EnsureRenderer();

        // Must run before Uno starts: mpv_create() only succeeds in this early window (see MpvRenderPlayer.Prewarm).
        Video.MpvRenderPlayer.Prewarm();

        // The application (not the RPC helper) owns the user's URI scheme handlers.
        LinuxStartup.RegisterUrlSchemes();

        var host = UnoPlatformHostBuilder.Create()
            .App(appFactory)
            .UseX11(b => b.ForceRenderingBackend(X11RenderingBackend.OpenGL))
            .Build();

        host.Run();
    }
}
