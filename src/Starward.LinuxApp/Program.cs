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

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .Build();

        host.Run();
    }
}

