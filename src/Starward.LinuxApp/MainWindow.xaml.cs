using System;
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
        Type initial = Environment.GetEnvironmentVariable("STARWARD_PROBE") switch
        {
            "webview" => typeof(WebViewProbePage),
            "media" => typeof(MediaProbePage),
            "environment" => typeof(EnvironmentPage),
            "selfquery" => typeof(SelfQueryPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(LauncherPage),
        };
        ContentFrame.Navigate(initial);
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
            "environment" => typeof(EnvironmentPage),
            "selfquery" => typeof(SelfQueryPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(LauncherPage),
        };

        if (ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
        }
    }
}
