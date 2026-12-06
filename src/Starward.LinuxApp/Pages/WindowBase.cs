using System;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Base class for secondary windows.
/// </summary>
/// <remarks>
/// The Windows version exposes a Win32 <c>HWND</c>, the per-monitor DPI, and DWM helpers for title bar
/// colour and drag rectangles. None of that exists here: the compositor owns window decorations and
/// scaling, so this class keeps only what is portable (show / hide / activate / centre) and reports
/// the scale the XAML root actually rasterises at.
/// </remarks>
public abstract class WindowBase : Window
{
    protected WindowBase()
    {
        Title = GetType().Name;
    }

    /// <summary>Rasterisation scale of this window's content, as reported by the XAML root.</summary>
    public double UIScale => Content?.XamlRoot?.RasterizationScale ?? 1d;

    public virtual void Show()
    {
        Activate();
    }

    public virtual void Hide()
    {
        AppWindow.Hide();
    }

    /// <summary>Centre in the work area of the current display.</summary>
    public virtual void CenterInScreen(int? width = null, int? height = null)
    {
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var work = area.WorkArea;

        if (width is > 0)
        {
            AppWindow.Resize(new Windows.Graphics.SizeInt32(width.Value, AppWindow.Size.Height));
        }

        if (height is > 0)
        {
            AppWindow.Resize(new Windows.Graphics.SizeInt32(AppWindow.Size.Width, height.Value));
        }

        AppWindow.Move(new Windows.Graphics.PointInt32(
            work.X + ((work.Width - AppWindow.Size.Width) / 2),
            work.Y + ((work.Height - AppWindow.Size.Height) / 2)));
    }
}
