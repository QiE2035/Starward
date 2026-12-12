// TaskbarIcon: the Linux stand-in for H.NotifyIcon's tray control.
//
// Responsible for: letting upstream `SystemTrayWindow.xaml` name a tray icon (commands, tooltip,
//                  icon) so the page compiles and the commands stay reachable.
// Not responsible for: the actual tray entry — that is Starward.Linux's StatusNotifierItem host,
//                      which upstream's Windows code reaches through H.NotifyIcon instead.
// Update when: upstream starts using H.NotifyIcon members that are not listed here, or when this
//              control is wired into the StatusNotifierItem host.

using System;
using System.Windows.Input;
using Microsoft.UI.Xaml.Controls;

namespace H.NotifyIcon;

/// <summary>Tray icon surface as upstream XAML uses it; the tray entry itself lives in Starward.Linux.</summary>
public sealed class TaskbarIcon : Grid
{
    public object? Icon { get; set; }

    public string? ToolTipText { get; set; }

    public ICommand? LeftClickCommand { get; set; }

    public ICommand? RightClickCommand { get; set; }

    public bool NoLeftClickDelay { get; set; }

    /// <summary>Upstream calls this once the icon is ready; nothing to create without a native tray.</summary>
    public void ForceCreate() { }

    public void Dispose() { }
}
