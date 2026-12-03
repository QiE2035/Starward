using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.LinuxApp.Pages;

namespace Starward.LinuxApp;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Nav.SelectedItem = Nav.MenuItems[0];
        ContentFrame.Navigate(typeof(LauncherPage));
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        var page = tag switch
        {
            "gacha" => typeof(GachaPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(LauncherPage),
        };

        if (ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
        }
    }
}
