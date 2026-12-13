using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using Vanara.PInvoke;
using Windows.Graphics;
using Windows.UI;

namespace Starward.Features;

public abstract partial class WindowBase : Window
{


    public IntPtr WindowHandle { get; private set; }

    private IntPtr InputSiteHandle { get; init; }


    /// <summary>
    /// Scale of the XamlRoot the window content is rendered into. The Skia backend gets it from the compositor's
    /// output scale instead of a per-window DPI, and the window is scaled by the host compositor anyway.
    /// </summary>
    public double UIScale => Content?.XamlRoot?.RasterizationScale ?? 1d;


    public static Microsoft.UI.WindowId MainWindowId { get; protected set; }



    public WindowBase()
    {
        // AppWindow.Id is a sequential counter on Uno's X11 backend (Interlocked.Increment in AppWindow's constructor),
        // so it is not an X drawable. The real id comes from the native window wrapper; it may not exist yet this
        // early, and Hide()/Show() resolve it again on first use.
        WindowHandle = Starward.Linux.Platform.X11WindowId.FromAppWindow(AppWindow);
        // The Windows path subclasses the compositor's child HWNDs to receive WM_* messages; the Skia backend has
        // no HWND chain and no message loop equivalent, so the subclass procedures below are simply never invoked.
        // Window-level events come from AppWindow/Window instead (see MainWindow's note).
        windowSubclassProc = new(WindowSubclassProc);
        inputSiteSubclassProc = new(InputSiteSubclassProc);
    }




    #region Message Loop



    private readonly ComCtl32.SUBCLASSPROC windowSubclassProc;

    private readonly ComCtl32.SUBCLASSPROC inputSiteSubclassProc;



    protected virtual unsafe IntPtr WindowSubclassProc(HWND hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, nuint uIdSubclass, IntPtr dwRefData)
    {
        return ComCtl32.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }



    protected virtual unsafe IntPtr InputSiteSubclassProc(HWND hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, nuint uIdSubclass, IntPtr dwRefData)
    {
        return ComCtl32.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }




    #endregion




    #region Window Method



    public virtual void Show()
    {
        AppWindow.Show(true);
        // Uno's X11 host maps the window in ShowCore only while WasShown is false, so a second Show() after Hide()
        // leaves it unmapped. Map it here; without this the tray's "show main window" row does nothing visible.
        Starward.Linux.Platform.X11WindowVisibility.Show(X11Handle);
        Activate();
    }



    public virtual void Hide()
    {
        // AppWindow.Hide() is an [Uno.NotImplemented] no-op on the Skia backend (it only raises Uno0001), so unmapping
        // is the whole implementation: the window manager withdraws the window, it leaves the taskbar, and the process
        // keeps running — the "minimize to the tray" close option.
        Starward.Linux.Platform.X11WindowVisibility.Hide(X11Handle);
    }



    /// <summary>
    /// X11 window id, resolved lazily: the native wrapper does not exist yet when the window object is constructed.
    /// </summary>
    private IntPtr X11Handle => WindowHandle != IntPtr.Zero
        ? WindowHandle
        : WindowHandle = Starward.Linux.Platform.X11WindowId.FromAppWindow(AppWindow);



    public virtual void Minimize()
    {
        // Minimize lives on the presenter, not on AppWindow. Uno's X11 presenter implements it with
        // XIconifyWindow, and the compositor then reports _NET_WM_STATE_HIDDEN for the window
        // (src/Uno.UI.Runtime.X11/UI/Windowing/X11NativeOverlappedPresenter.cs), so this is a real minimize.
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Minimize();
        }
    }



    public virtual void CenterInScreen(int? width = null, int? height = null)
    {
        width = width <= 0 ? null : width;
        height = height <= 0 ? null : height;
        // UIScale reads RasterizationScale off the XamlRoot. Windows has a window before the content exists,
        // so the value is already right there; the Skia host only learns its scale from the first layout, and
        // until then the fallback of 1 leaves a HiDPI window a fifth too small. Defer this one round.
        if (width is not null && Content is FrameworkElement pending && pending.XamlRoot is null)
        {
            void CenterOnLoaded(object sender, RoutedEventArgs e)
            {
                pending.Loaded -= CenterOnLoaded;
                CenterInScreen(width, height);
            }
            pending.Loaded += CenterOnLoaded;
            return;
        }
        Microsoft.UI.WindowId windowId = MainWindowId.Value == 0 ? AppWindow.Id : MainWindowId;
        DisplayArea display = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Nearest);
        double scale = UIScale;
        int w = (int)((width * scale) ?? AppWindow.Size.Width);
        int h = (int)((height * scale) ?? AppWindow.Size.Height);
        int x = display.WorkArea.X + (display.WorkArea.Width - w) / 2;
        int y = display.WorkArea.Y + (display.WorkArea.Height - h) / 2;
        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
    }



    public void SetIcon(string? iconPath = null)
    {
        // No HICON on Linux: when the caller passes nothing the icon comes from the .desktop entry, so only an
        // explicit path is honoured here.
        if (!string.IsNullOrWhiteSpace(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }



    #endregion




    #region Theme



    public void SetDragRectangles(params RectInt32[] value)
    {
        if (AppWindowTitleBar.IsCustomizationSupported() && AppWindow.TitleBar.ExtendsContentIntoTitleBar == true)
        {
            AppWindow.TitleBar.SetDragRectangles(value);
        }
    }


    public void AdaptTitleBarButtonColorToActuallTheme()
    {
        if (AppWindowTitleBar.IsCustomizationSupported() && AppWindow.TitleBar.ExtendsContentIntoTitleBar == true)
        {
            var titleBar = AppWindow.TitleBar;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            if (Content is FrameworkElement element)
            {
                switch (element.ActualTheme)
                {
                    case ElementTheme.Default:
                        break;
                    case ElementTheme.Light:
                        titleBar.ButtonForegroundColor = Colors.Black;
                        titleBar.ButtonHoverForegroundColor = Colors.Black;
                        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x20, 0x00, 0x00, 0x00);
                        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0xFF, 0x99, 0x99, 0x99);
                        break;
                    case ElementTheme.Dark:
                        titleBar.ButtonForegroundColor = Colors.White;
                        titleBar.ButtonHoverForegroundColor = Colors.White;
                        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF);
                        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0xFF, 0x99, 0x99, 0x99);
                        break;
                    default:
                        break;
                }
            }
        }
    }



    public virtual void ChangeAccentColor(Color? backColor = null, Color? foreColor = null)
    {
        if (Content is FrameworkElement element)
        {
            if (element.ActualTheme is ElementTheme.Dark)
            {
                element.RequestedTheme = ElementTheme.Light;
                element.RequestedTheme = ElementTheme.Dark;
            }
            if (element.ActualTheme is ElementTheme.Light)
            {
                element.RequestedTheme = ElementTheme.Dark;
                element.RequestedTheme = ElementTheme.Light;
            }
        }
    }



    /// <summary>
    /// uxtheme's undocumented ordinal 132 does not exist on Linux. The application requests the dark theme in
    /// <c>App</c>'s constructor, so report what the application actually renders.
    /// </summary>
    protected static bool ShouldAppsUseDarkMode() => true;


    /// <summary>Ordinal 138 equivalent: the system preference follows the freedesktop color-scheme hint.</summary>
    protected static bool ShouldSystemUseDarkMode() => Starward.Linux.Platform.DesktopTheme.PrefersDark;



    #endregion


}
