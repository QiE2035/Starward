using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Starward.Linux.Tray;

namespace Starward.LinuxApp;

public partial class App : Application
{
    public static App? Current { get; private set; }

    public Window? MainWindow { get; private set; }

    private TrayService? _tray;

    public App()
    {
        Current = this;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();
        _ = StartTrayAsync();
    }

    private async Task StartTrayAsync()
    {
        try
        {
            _tray = await TrayService.StartAsync(TrayItemInfo.Default);
            _tray.Activated += (_, _) =>
            {
                MainWindow?.DispatcherQueue.TryEnqueue(() => MainWindow.Activate());
            };
            Console.Error.WriteLine($"[starward] tray registered={_tray.IsRegistered} name={_tray.ServiceName}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[starward] tray unavailable: {ex.Message}");
        }
    }
}
