using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Starward.LinuxApp;

/// <summary>
/// A second top level window that shows one page, the stand-in for the Windows build's separate views.
/// </summary>
/// <remarks>
/// <para>
/// Upstream keeps a view per game: the main window lists everything, and a game can be pulled out into
/// its own window so it survives the main window being minimised or switched. WinUI gives that for free
/// through <c>ViewHost</c>; here it is one frame in one window, with the same navigation parameter the
/// in-window path uses, so a page cannot tell the two apart.
/// </para>
/// <para>
/// Windows are not tracked in a static registry: whichever page opened one closes it, and closing the
/// main window is what ends the process.
/// </para>
/// </remarks>
public sealed class SecondaryWindow : Window
{
    private readonly Frame _frame = new();

    private SecondaryWindow(string title)
    {
        Title = title;
        Content = _frame;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1024, 640));
    }

    /// <summary>
    /// Opens <paramref name="pageType"/> in its own window, activated and ready for input.
    /// </summary>
    /// <param name="pageType">Page to host; it receives <paramref name="parameter"/> as navigation argument.</param>
    /// <param name="parameter">Same parameter shape the in-window navigation uses.</param>
    /// <param name="title">Window title, usually the game name.</param>
    public static SecondaryWindow Open(Type pageType, object? parameter = null, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(pageType);

        var window = new SecondaryWindow(title ?? pageType.Name);
        window._frame.Navigate(pageType, parameter);
        window.Activate();
        return window;
    }
}
