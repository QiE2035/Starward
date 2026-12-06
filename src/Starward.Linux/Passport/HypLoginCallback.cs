using System;
using System.Collections.Generic;

namespace Starward.Linux.Passport;

/// <summary>What the login page handed back: the ticket the token exchange needs, plus the token it also returned.</summary>
public sealed record HypLoginCallback(string LoginTicket, string? TokenId, string? TokenType)
{
    public bool HasToken => !string.IsNullOrEmpty(TokenId);
}


/// <summary>
/// Recognises and decodes the HYP login callback.
/// </summary>
/// <remarks>
/// The page returns to one of two shapes depending on how the flow ended: the custom scheme we registered
/// (<c>starward-hyp-login://callback?login_ticket=…</c>), or the https callback URL of the service itself
/// (<c>https://hyp-api.mihoyo.com/hyp/hyp-connect:callback?login_ticket=…</c>). Matching on "contains
/// hyp-connect" is not enough: the login page's own address carries that word in a query parameter, so the
/// very first navigation would look like a callback.
/// </remarks>
public static class HypLoginCallbackParser
{
    /// <summary>The scheme registered in <see cref="Starward.Linux.Interop.UrlSchemeRegistration"/>.</summary>
    public const string Scheme = "starward-hyp-login";

    /// <summary>The service's own callback, which the page navigates to when the flow stays on https.</summary>
    public const string HttpsCallback = "https://hyp-api.mihoyo.com/hyp/hyp-connect:callback";


    /// <summary>True when <paramref name="uri"/> is a login result rather than an ordinary page load.</summary>
    public static bool IsCallback(string? uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return false;
        }
        if (uri.StartsWith(Scheme + "://", StringComparison.OrdinalIgnoreCase)
            || uri.StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return uri.StartsWith(HttpsCallback, StringComparison.OrdinalIgnoreCase);
    }


    /// <summary>Decodes the ticket, or null when the URI carries no <c>login_ticket</c>.</summary>
    public static HypLoginCallback? Parse(string? uri)
    {
        if (!IsCallback(uri))
        {
            return null;
        }

        string source = uri!;
        string pairs = string.Empty;
        int question = source.IndexOf('?');
        int hash = source.IndexOf('#');
        if (question >= 0)
        {
            int end = hash > question ? hash : source.Length;
            pairs = source[(question + 1)..end];
        }
        if (hash >= 0)
        {
            // Some builds of the page put the pairs after the marker instead of in the query.
            pairs = pairs.Length == 0 ? source[(hash + 1)..] : pairs + "&" + source[(hash + 1)..];
        }

        Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
        foreach (string pair in pairs.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=');
            if (equals <= 0)
            {
                continue;
            }
            // A form-encoded plus is a space; Uri.UnescapeDataString leaves it alone, so do it here.
            values[pair[..equals]] = Uri.UnescapeDataString(pair[(equals + 1)..].Replace('+', ' '));
        }

        if (!values.TryGetValue("login_ticket", out string? ticket) || string.IsNullOrWhiteSpace(ticket))
        {
            return null;
        }
        values.TryGetValue("token_id", out string? tokenId);
        values.TryGetValue("token_type", out string? tokenType);
        return new HypLoginCallback(ticket, tokenId, tokenType);
    }
}
