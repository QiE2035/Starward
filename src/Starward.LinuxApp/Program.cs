using System;
using System.Linq;
using Starward.Linux.Interop;
using Uno.UI.Hosting;

namespace Starward.LinuxApp;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var singleInstance = new SingleInstanceService("com.starward.linux");
        if (!singleInstance.TryStart(args.Skip(1).ToArray()))
        {
            Console.Error.WriteLine("[starward] another instance is running; forwarded command line.");
            return;
        }

        singleInstance.SecondInstance += forwarded =>
        {
            Console.Error.WriteLine($"[starward] second instance: {string.Join(' ', forwarded)}");
            App.Current?.MainWindow?.DispatcherQueue.TryEnqueue(() => App.Current.MainWindow.Activate());
        };

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .Build();

        host.Run();
    }
}
