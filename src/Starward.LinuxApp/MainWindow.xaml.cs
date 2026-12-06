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
            "hyplogin" => typeof(HypLoginPage),
            "cloud" => typeof(LauncherPage),
            "media" => typeof(MediaProbePage),
            "environment" => typeof(EnvironmentPage),
            "selfquery" => typeof(SelfQueryPage),
            "window" => typeof(LauncherPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(LauncherPage),
        };
        ContentFrame.Navigate(initial);

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "gacha")
        {
            // Probe hook: import whatever STARWARD_PROBE_UIGF points at, then let the page settle for capture.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2000);
                ContentFrame.Navigate(typeof(GachaPage), null);
                await System.Threading.Tasks.Task.Delay(500);
                if (ContentFrame.Content is GachaPage page)
                {
                    page.ProbeImport(Environment.GetEnvironmentVariable("STARWARD_PROBE_UIGF") ?? string.Empty);
                    await System.Threading.Tasks.Task.Delay(500);
                    string? export = Environment.GetEnvironmentVariable("STARWARD_PROBE_EXPORT");
                    if (!string.IsNullOrEmpty(export))
                    {
                        page.ProbeExport(export);
                    }
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "window")
        {
            // Probe hook: open the second window automatically so the multi-window path can be checked
            // without a pointer.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                SecondaryWindow.Open(typeof(LauncherPage), new Starward.Core.GameBiz(Starward.Core.GameBiz.hk4e_cn), "Starward · 原神");
            });
        }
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
            "window" => typeof(LauncherPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(LauncherPage),
        };

        if (ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
        }
    }
}
