// Protocol URLs arriving on the command line.
//
// Responsible for: pulling the first starward:// or starward-hyp-login:// argument out of a
//                  command line, whether it is argv joined by spaces or a quoted shell line.
// Not responsible for: dispatching the URL, single-instance routing (AppInstance), or scheme
//                      registration (UrlSchemeRegistration).
// Update when: another Starward URL scheme is registered and should activate the app.

using System;
using System.Text;

namespace Starward.Linux.Interop;

public static class UrlSchemeArguments
{
    /// <summary>
    /// Finds the first registered URL in <paramref name="commandLine"/>. Returns false when none is present.
    /// </summary>
    public static bool TryGetUrl(string? commandLine, out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return false;
        }

        var token = new StringBuilder();
        bool quoted = false;
        foreach (char c in commandLine)
        {
            if (c == '"')
            {
                quoted = !quoted;
                continue;
            }
            if (!quoted && char.IsWhiteSpace(c))
            {
                if (TryTakeUrl(token, out url))
                {
                    return true;
                }
                continue;
            }
            token.Append(c);
        }
        return TryTakeUrl(token, out url);
    }

    private static bool TryTakeUrl(StringBuilder token, out string url)
    {
        if (token.Length > 0)
        {
            string value = token.ToString();
            if (value.StartsWith("starward://", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("starward-hyp-login://", StringComparison.OrdinalIgnoreCase))
            {
                url = value;
                return true;
            }
        }
        token.Clear();
        url = string.Empty;
        return false;
    }
}
