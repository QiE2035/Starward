// Mapping the X11 window that Uno's windowing layer leaves alone.
//
// Responsible for: hiding and re-showing the top-level X11 window behind a Uno AppWindow, which Uno 7.0 does not
//                  do itself (Microsoft.UI.Windowing.AppWindow.Hide() is an [Uno.NotImplemented] no-op, and
//                  X11WindowWrapper.ShowCore only maps the first time, so the second Show() is a no-op too).
// Not responsible for: creating, sizing or positioning windows, presenters, or window-manager decoration —
//                  those stay in Uno and in the presenters.
// Update when: Uno implements AppWindow.Hide()/Show() for the X11 backend; this file then goes away.

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Starward.Linux.Platform;

/// <summary>
/// Withdraws and re-maps a top-level X11 window, the way an <c>XUnmapWindow</c>-style hide works.
/// </summary>
/// <remarks>
/// Unmapping the client window makes the window manager withdraw it: it leaves the taskbar and the screen while the
/// process keeps running — exactly the "hide to the tray" the close option promises. <c>XMapWindow</c> sends a
/// <c>MapRequest</c> again, so the window manager re-manages and de-iconifies the window.
/// </remarks>
public static class X11WindowVisibility
{
    private const string LibX11 = "libX11.so.6";

    /// <summary>ICCCM <c>RevertToParent</c>.</summary>
    private const int RevertToParent = 2;

    /// <summary><c>CurrentTime</c>, i.e. let the server stamp the request.</summary>
    private static readonly IntPtr CurrentTime = IntPtr.Zero;

    private static readonly object _sync = new();

    private static IntPtr _display;


    /// <summary>
    /// Hides the window. Returns false when there is no X server to talk to (a Wayland-native or framebuffer session).
    /// </summary>
    public static bool Hide(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return false;
        }

        return OnDisplay(display =>
        {
            _ = XUnmapWindow(display, window);
            _ = XSync(display, false);
            _ = XFlush(display);
        });
    }


    /// <summary>
    /// Puts the window back on screen and asks for the keyboard focus.
    /// </summary>
    /// <remarks>
    /// The window manager decides the final placement, so this only raises the window and hands it the input focus;
    /// a compositor that refuses focus leaves the window visible, which is the part that matters.
    /// </remarks>
    public static bool Show(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return false;
        }

        return OnDisplay(display =>
        {
            // A MapRequest that arrives while the window manager is still processing our XUnmapWindow is dropped, and
            // nothing re-sends it once the client believes the window is mapped, so the window stays hidden. Mapping
            // again after a round trip to the server gives the window manager a second, ordered request; mapping an
            // already mapped window is a no-op.
            _ = XMapWindow(display, window);
            _ = XSync(display, false);
            Thread.Sleep(30);
            _ = XMapWindow(display, window);
            _ = XRaiseWindow(display, window);
            _ = XSetInputFocus(display, window, RevertToParent, CurrentTime);
            _ = XSync(display, false);
            _ = XFlush(display);
        });
    }


    private static bool OnDisplay(Action<IntPtr> action)
    {
        lock (_sync)
        {
            try
            {
                _display = _display != IntPtr.Zero ? _display : XOpenDisplay(null);
                if (_display == IntPtr.Zero)
                {
                    return false;
                }

                action(_display);
                return true;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                Debug.WriteLine($"[x11] window visibility unavailable: {ex.Message}");
                return false;
            }
        }
    }


    [DllImport(LibX11)]
    private static extern IntPtr XOpenDisplay([MarshalAs(UnmanagedType.LPUTF8Str)] string? name);

    [DllImport(LibX11)]
    private static extern int XUnmapWindow(IntPtr display, IntPtr window);

    [DllImport(LibX11)]
    private static extern int XMapWindow(IntPtr display, IntPtr window);

    [DllImport(LibX11)]
    private static extern int XRaiseWindow(IntPtr display, IntPtr window);

    [DllImport(LibX11)]
    private static extern int XSetInputFocus(IntPtr display, IntPtr window, int revertTo, IntPtr time);

    [DllImport(LibX11)]
    private static extern int XFlush(IntPtr display);

    [DllImport(LibX11)]
    private static extern int XSync(IntPtr display, [MarshalAs(UnmanagedType.Bool)] bool discard);
}
