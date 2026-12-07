using System;
using Starward.Linux.Interop;
using Uno.UI.Hosting;

namespace Starward.LinuxApp;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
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

