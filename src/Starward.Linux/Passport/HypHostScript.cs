using System;
using System.IO;
using System.Reflection;

namespace Starward.Linux.Passport;

/// <summary>
/// The host script the HYP login page needs: it defines the <c>HYPClient</c>/<c>CefViewQuery</c>
/// surface the bundle calls, forwards those calls to the host through
/// <c>window.chrome.webview</c>, and hides the page chrome so only the login dialog shows.
/// </summary>
/// <remarks>
/// Kept in sync with <c>src/Starward/Features/Passport/HypLoginWindow.xaml.cs</c> (<c>JsScript</c>);
/// the script lives in a .js resource so it can be read and diffed as JavaScript rather than as a
/// C# string literal.
/// </remarks>
public static class HypHostScript
{
    private const string ResourceName = "Starward.Linux.Passport.hyp-login-host.js";

    private static readonly Lazy<string> _text = new(Load);

    /// <summary>The script, ready for <c>AddScriptToExecuteOnDocumentCreatedAsync</c>.</summary>
    public static string Text => _text.Value;

    private static string Load()
    {
        using var stream = typeof(HypHostScript).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"缺少嵌入资源 {ResourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
