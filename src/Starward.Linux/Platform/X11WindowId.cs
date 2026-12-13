// Reaching the native X11 window handle that Uno does not expose on AppWindow.
//
// Responsible for: reading the X11 window id (the X drawable) behind a Microsoft.UI.Windowing.AppWindow.
// Not responsible for: doing anything with the window — hide/show live in X11WindowVisibility; windowing policy
//                  stays in Uno and in the presenters.
// Update when: Uno exposes the native handle through a public API (Win32Interop.GetWindowFromWindowId is still
//                  [Uno.NotImplemented]); this file then goes away.
//
// Why reflection: AppWindow.Id is a sequential counter (`Interlocked.Increment` in AppWindow's constructor), not an
// X id, so the value upstream Starward stores in WindowBase.WindowHandle is useless on X11. The only reachable path is
// AppWindow.NativeAppWindow (internal) → INativeAppWindow.NativeWindow (public) → Uno.UI.NativeElementHosting.
// X11NativeWindow.WindowId (public). Steps are looked up by name and every one of them is optional: on another
// Uno version the whole thing returns IntPtr.Zero and the caller falls back to leaving the window alone.

using System;
using System.Diagnostics;
using System.Reflection;

namespace Starward.Linux.Platform;

/// <summary>
/// Resolves the X11 window id behind a Uno <c>AppWindow</c> instance.
/// </summary>
public static class X11WindowId
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;


    /// <summary>
    /// Returns the X11 window id of <paramref name="appWindow"/>, or <see cref="IntPtr.Zero"/> when this Uno version
    /// does not look the way we expect.
    /// </summary>
    /// <param name="appWindow">The <c>Microsoft.UI.Windowing.AppWindow</c> instance, passed as <see cref="object"/>
    /// so this assembly does not have to name the type.</param>
    public static IntPtr FromAppWindow(object? appWindow)
    {
        if (appWindow is null)
        {
            return IntPtr.Zero;
        }

        try
        {
            // AppWindow.NativeAppWindow → BaseWindowImplementation
            object? implementation = appWindow.GetType().GetProperty("NativeAppWindow", Members)?.GetValue(appWindow);
            // BaseWindowImplementation.NativeWindow → X11NativeWindow (its WindowId is public)
            object? nativeWindow = implementation?.GetType().GetProperty("NativeWindow", Members)?.GetValue(implementation);
            if (nativeWindow?.GetType().GetProperty("WindowId", Members)?.GetValue(nativeWindow) is IntPtr window)
            {
                return window;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[x11] cannot resolve the window id of {appWindow.GetType().FullName}: {ex.Message}");
        }

        return IntPtr.Zero;
    }

}
