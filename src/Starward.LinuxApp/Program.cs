using System;
using Starward.Linux.Codec;
using Starward.Linux.Interop;
using Uno.UI.Hosting;

namespace Starward.LinuxApp;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Codec 只发布 Windows 目标框架，DllImport 名字需要映射到系统库；必须早于任何解码调用。
        CodecNativeLibraries.Register();

        // Must run before Uno's host starts: WebKit reads this at initialisation.
        WebViewEnvironment.EnsureRenderer();

#if UPSTREAM_SPIKE
        if (Probes.UpstreamProbe.TryRun() is { } exitCode)
        {
            Environment.ExitCode = exitCode;
            return;
        }
#endif

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .Build();

        host.Run();
    }
}
