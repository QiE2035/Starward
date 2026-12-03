using Microsoft.UI.Xaml;

namespace Starward.LinuxApp;

public partial class App : Application
{
    public static App? Current { get; private set; }

    public Window? MainWindow { get; private set; }

    public App()
    {
        Current = this;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
