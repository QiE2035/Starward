using System.Collections.Generic;
using System.Linq;
using Starward.Linux.Tray;
using Xunit;

namespace Starward.Tests.Tray;

/// <summary>
/// The tray menu is upstream's two rows; these cases pin the mapping so a change here cannot silently diverge
/// from <c>SystemTrayWindow.xaml</c> (its buttons are <c>ShowMainWindowCommand</c> then <c>ExitCommand</c>).
/// </summary>
public sealed class SystemTrayMenuTests
{
    [Fact]
    public void The_rows_are_upstream_s_two_in_the_same_order()
    {
        IReadOnlyList<MenuItem> rows = SystemTrayMenu.Build("Launcher", "Exit");

        Assert.Equal(2, rows.Count);
        Assert.Equal("Launcher", rows[0].Label);
        Assert.Equal(SystemTrayMenu.ShowMainWindowAction, rows[0].Action);
        Assert.Equal("Exit", rows[1].Label);
        Assert.Equal(SystemTrayMenu.ExitAction, rows[1].Action);
        Assert.All(rows, row => Assert.False(row.IsSeparator));
    }


    [Fact]
    public void No_row_uses_the_invisible_root_id()
    {
        IReadOnlyList<MenuItem> rows = SystemTrayMenu.Build("Launcher", "Exit");

        Assert.DoesNotContain(rows, row => row.Id == DbusMenuHost.RootId);
        Assert.Equal(rows.Count, rows.Select(row => row.Id).ToHashSet().Count);
    }


    [Fact]
    public void The_first_row_opens_the_main_window_and_nothing_else()
    {
        int shown = 0;
        int exited = 0;

        bool handled = SystemTrayMenu.Invoke(SystemTrayMenu.ShowMainWindowAction, () => shown++, () => exited++);

        Assert.True(handled);
        Assert.Equal(1, shown);
        Assert.Equal(0, exited);
    }


    [Fact]
    public void The_second_row_exits_and_nothing_else()
    {
        int shown = 0;
        int exited = 0;

        bool handled = SystemTrayMenu.Invoke(SystemTrayMenu.ExitAction, () => shown++, () => exited++);

        Assert.True(handled);
        Assert.Equal(0, shown);
        Assert.Equal(1, exited);
    }


    [Fact]
    public void An_unknown_action_is_reported_instead_of_being_swallowed()
    {
        int shown = 0;
        int exited = 0;

        bool handled = SystemTrayMenu.Invoke("settings", () => shown++, () => exited++);

        Assert.False(handled);
        Assert.Equal(0, shown);
        Assert.Equal(0, exited);
    }
}
