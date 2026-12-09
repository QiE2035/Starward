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


    public IntPtr WindowHandle { get; private init; }

    private IntPtr InputSiteHandle { get; init; }


#if STARWARD_LINUX
    /// <summary>
    /// Scale of the XamlRoot the window content is rendered into. The Skia backend gets it from the compositor's
    /// output scale instead of a per-window DPI, and the window is scaled by the host compositor anyway.
    /// </summary>
    public double UIScale => Content?.XamlRoot?.RasterizationScale ?? 1d;
#else
    public double UIScale => User32.GetDpiForWindow(WindowHandle) / 96d;
#endif


    public static Microsoft.UI.WindowId MainWindowId { get; protected set; }



    public WindowBase()
    {
        WindowHandle = (IntPtr)AppWindow.Id.Value;
#if STARWARD_LINUX
        // The Windows path subclasses the compositor's child HWNDs to receive WM_* messages; the Skia backend has
        // no HWND chain and no message loop equivalent, so the subclass procedures below are simply never invoked.
        // Window-level events come from AppWindow/Window instead (see MainWindow's note).
        windowSubclassProc = new(WindowSubclassProc);
        inputSiteSubclassProc = new(InputSiteSubclassProc);
#else
        HWND bridge = (IntPtr)User32.FindWindowEx(WindowHandle, IntPtr.Zero, "Microsoft.UI.Content.DesktopChildSiteBridge", null);
        InputSiteHandle = (IntPtr)User32.FindWindowEx(bridge, IntPtr.Zero, "InputSiteWindowClass", null);
        windowSubclassProc = new(WindowSubclassProc);
        inputSiteSubclassProc = new(InputSiteSubclassProc);
        ComCtl32.SetWindowSubclass(WindowHandle, windowSubclassProc, 1001, IntPtr.Zero);
        ComCtl32.SetWindowSubclass(InputSiteHandle, inputSiteSubclassProc, 1002, IntPtr.Zero);
#endif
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
#if STARWARD_LINUX
        AppWindow.Show(true);
        Activate();
#else
        AppWindow.Show(true);
        AppWindow.MoveInZOrderAtTop();
        User32.ShowWindow(WindowHandle, ShowWindowCommand.SW_SHOWNORMAL);
        User32.SetForegroundWindow(WindowHandle);
#endif
    }



    public virtual void Hide()
    {
        AppWindow.Hide();
    }



    public virtual void Minimize()
    {
#if STARWARD_LINUX
        // The Skia backend's AppWindow has no minimize; the compositor owns window state.
        AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
#else
        User32.ShowWindow(WindowHandle, ShowWindowCommand.SW_MINIMIZE);
#endif
    }



    public virtual void CenterInScreen(int? width = null, int? height = null)
    {
        width = width <= 0 ? null : width;
        height = height <= 0 ? null : height;
#if STARWARD_LINUX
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
#endif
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
#if STARWARD_LINUX
        // No HICON on Linux: the icon comes from the .desktop entry, so only an explicit path is honoured.
        if (!string.IsNullOrWhiteSpace(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
        return;
#endif
        if (string.IsNullOrWhiteSpace(iconPath))
        {
            nint hInstance = Kernel32.GetModuleHandle(null).DangerousGetHandle();
            nint hIcon = User32.LoadIcon(hInstance, "#32512").DangerousGetHandle();
            AppWindow.SetIcon(Win32Interop.GetIconIdFromIcon(hIcon));
        }
        else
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



#if STARWARD_LINUX
    /// <summary>
    /// uxtheme's undocumented ordinal 132 does not exist on Linux. The application requests the dark theme in
    /// <c>App</c>'s constructor, so report what the application actually renders.
    /// </summary>
    protected static bool ShouldAppsUseDarkMode() => true;


    /// <summary>Ordinal 138 equivalent: the system preference follows the freedesktop color-scheme hint.</summary>
    protected static bool ShouldSystemUseDarkMode() => Starward.Linux.Platform.DesktopTheme.PrefersDark;
#else
    [return: MarshalAs(UnmanagedType.Bool)]
    [LibraryImport("uxtheme.dll", EntryPoint = "#132", SetLastError = true)]
    protected static partial bool ShouldAppsUseDarkMode();


    [return: MarshalAs(UnmanagedType.Bool)]
    [LibraryImport("uxtheme.dll", EntryPoint = "#138", SetLastError = true)]
    protected static partial bool ShouldSystemUseDarkMode();
#endif



    #endregion


}
