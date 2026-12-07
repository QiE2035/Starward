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
        // Spike only: run the upstream initialisation path on its own and report where it stops, so the
        // platform seams are measured instead of guessed.
        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "upstream-config")
        {
            try
            {
                Console.Error.WriteLine($"[upstream] xdg={Environment.GetEnvironmentVariable("XDG_DATA_HOME")} appdata={Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)} desktop={Environment.GetFolderPath(Environment.SpecialFolder.Desktop)} local={Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)} root={Starward.Linux.Platform.AppDataLayout.Root} config={Starward.Linux.Platform.AppDataLayout.ConfigPath} home={Environment.GetEnvironmentVariable("HOME")}");
                Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
                Starward.AppConfig.CheckEnviroment();
                Console.Error.WriteLine($"[upstream] CheckEnviroment ok: cache={Starward.AppConfig.CacheFolder} data={Starward.AppConfig.UserDataFolder} config={Starward.AppConfig.ConfigPath}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[upstream] CheckEnviroment failed:\n{ex}");
            }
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

