// User-facing error box for Linux.
//
// Responsible for: reporting a fatal or blocking error when the app has no window yet (and therefore
//                  cannot show a ContentDialog).
// Not responsible for: logging — callers log as well; this only puts the text where a person can see it.
// Update when: there is a real dialog surface (portal notification / GTK dialog) to route through.

using System;

namespace Starward.Linux.Platform;

public static class PlatformDialog
{
    /// <summary>Shows a blocking error the way a bare Win32 MessageBox would: text on the console, exit code untouched.</summary>
    public static void Error(string text, string caption = "Starward")
    {
        Console.Error.WriteLine($"{caption}: {text}");
    }
}
