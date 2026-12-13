// SystemTrayMenu: the rows the tray item's right-click menu exposes, and what a click on each one means.
//
// Responsible for: turning the two rows upstream `Features/ViewHost/SystemTrayWindow.xaml` draws into
//                  DBusMenu rows (same order, same two actions), and mapping a clicked action name back to
//                  the app method the upstream command calls.
// Not responsible for: exporting the menu over D-Bus (`DbusMenuHost`), the tray item itself (`TrayService`),
//                      or what the actions do — the caller passes those in as delegates; the labels come from
//                      the caller as the same `Lang` values the XAML binds (`MainPage_Launcer`, `Common_Exit`).
// Update when: upstream SystemTrayWindow.xaml gains, loses or reorders a row.

using System;
using System.Collections.Generic;

namespace Starward.Linux.Tray;

/// <summary>
/// The tray menu, kept identical to upstream's: <c>ShowMainWindowCommand</c> then <c>ExitCommand</c>.
/// </summary>
public static class SystemTrayMenu
{
    /// <summary>Action name of the row that upstream binds to <c>ShowMainWindowCommand</c>.</summary>
    public const string ShowMainWindowAction = "show-main-window";

    /// <summary>Action name of the row that upstream binds to <c>ExitCommand</c>.</summary>
    public const string ExitAction = "exit";

    /// <summary>DBusMenu id of the first row; <see cref="DbusMenuHost.RootId"/> (0) is the invisible root.</summary>
    public const int FirstRowId = 1;

    /// <summary>
    /// Builds the rows in upstream's order. The labels are the localized strings the upstream XAML binds,
    /// passed in so this assembly stays free of the application's resource lookups.
    /// </summary>
    public static IReadOnlyList<MenuItem> Build(string showMainWindowLabel, string exitLabel) =>
    [
        new MenuItem(FirstRowId, showMainWindowLabel, ShowMainWindowAction),
        new MenuItem(FirstRowId + 1, exitLabel, ExitAction),
    ];

    /// <summary>
    /// Runs the row named by <paramref name="action"/>. The panel talks D-Bus, so the caller marshals this onto
    /// the UI thread; an unknown action (a panel echoing something else) is reported rather than swallowed.
    /// </summary>
    public static bool Invoke(string action, Action showMainWindow, Action exit)
    {
        ArgumentNullException.ThrowIfNull(showMainWindow);
        ArgumentNullException.ThrowIfNull(exit);

        switch (action)
        {
            case ShowMainWindowAction:
                showMainWindow();
                return true;
            case ExitAction:
                exit();
                return true;
            default:
                return false;
        }
    }
}
