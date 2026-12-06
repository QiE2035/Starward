using Tmds.DBus.Protocol;

namespace Starward.Linux.Capture;

/// <summary>Result of an XDG portal screenshot: the file the portal wrote.</summary>
public sealed record PortalScreenshot(uint Response, string? Path);

/// <summary>
/// Screenshots through <c>org.freedesktop.portal.Screenshot</c>.
/// </summary>
/// <remarks>
/// The portal is the contract here: it works on Wayland and on X11, asks the compositor for
/// permission, and does not depend on any distribution-specific tool. The reply arrives as a
/// <c>Response</c> signal on a request object whose path derives from the caller's unique bus name
/// and the handle token, so the path is known before the call and no signal can be missed.
/// </remarks>
public static class ScreenshotPortal
{
    public const string Service = "org.freedesktop.portal.Desktop";
    public const string ObjectPath = "/org/freedesktop/portal/desktop";
    public const string ScreenshotInterface = "org.freedesktop.portal.Screenshot";
    public const string RequestInterface = "org.freedesktop.portal.Request";

    /// <summary>Portal reply code for "the user approved".</summary>
    public const uint ResponseSuccess = 0;

    /// <summary>
    /// The request object path per the portal contract: unique name without the leading colon, dots
    /// replaced by underscores, plus the handle token.
    /// </summary>
    public static string BuildRequestPath(string uniqueName, string handleToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(uniqueName);
        ArgumentException.ThrowIfNullOrEmpty(handleToken);
        var sender = uniqueName.StartsWith(':') ? uniqueName[1..] : uniqueName;
        return $"{ObjectPath}/request/{sender.Replace('.', '_')}/{handleToken}";
    }

    /// <summary>Build the <c>a{sv}</c> option dictionary for <c>Screenshot</c>.</summary>
    public static Dictionary<string, VariantValue> BuildOptions(bool interactive, string handleToken) => new()
    {
        ["handle_token"] = VariantValue.String(handleToken),
        ["interactive"] = VariantValue.Bool(interactive),
        ["modal"] = VariantValue.Bool(false),
    };

    /// <summary>
    /// Ask the portal for a screenshot. Returns the portal's reply code and, on success, the path of
    /// the captured PNG. <paramref name="interactive"/> shows the region/window picker.
    /// </summary>
    public static async Task<PortalScreenshot> CaptureAsync(
        DBusConnection connection,
        bool interactive = false,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var uniqueName = connection.UniqueName ?? throw new InvalidOperationException("The connection has no unique name yet.");
        var token = "starward_" + Guid.NewGuid().ToString("N")[..12];
        var requestPath = BuildRequestPath(uniqueName, token);

        var completion = new TaskCompletionSource<PortalScreenshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = await connection.WatchSignalAsync(
            sender: null,
            path: requestPath,
            @interface: RequestInterface,
            signal: "Response",
            reader: ReadResponse,
            handler: (Exception? error, PortalScreenshot value) =>
            {
                if (error is not null)
                {
                    completion.TrySetException(error);
                }
                else
                {
                    completion.TrySetResult(value);
                }
            },
            readerState: null,
            emitOnCapturedContext: false,
            flags: ObserverFlags.None).ConfigureAwait(false);

        await CallScreenshotAsync(connection, interactive, token, cancellationToken).ConfigureAwait(false);

        using (registration)
        {
                var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout ?? TimeSpan.FromSeconds(interactive ? 120 : 20));
            using (timeoutSource.Token.Register(() => completion.TrySetCanceled(timeoutSource.Token)))
            {
                return await completion.Task.ConfigureAwait(false);
            }
        }
    }

    private static PortalScreenshot ReadResponse(Message message, object? state)
    {
        var reader = message.GetBodyReader();
        var response = reader.ReadUInt32();
        var results = reader.ReadDictionaryOfStringToVariantValue();
        string? path = null;
        if (results.TryGetValue("uri", out var uri) && uri.Type == VariantValueType.String)
        {
            path = ToLocalPath(uri.GetString());
        }

        return new PortalScreenshot(response, path);
    }

    /// <summary>Portal hands back a <c>file://</c> URI; the rest of the app works on paths.</summary>
    public static string? ToLocalPath(string? uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return null;
        }

        if (!uri.StartsWith("file://", StringComparison.Ordinal))
        {
            return uri;
        }

        return Uri.TryCreate(uri, UriKind.Absolute, out var parsed) ? parsed.LocalPath : null;
    }

    private static async Task CallScreenshotAsync(
        DBusConnection connection,
        bool interactive,
        string token,
        CancellationToken cancellationToken)
    {
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            destination: Service,
            path: ObjectPath,
            @interface: ScreenshotInterface,
            member: "Screenshot",
            signature: "sa{sv}");

        writer.WriteString(string.Empty);
        writer.WriteDictionary(BuildOptions(interactive, token));

        var message = writer.CreateMessage();
        await connection.CallMethodAsync(message, static (reply, _) => reply.GetBodyReader().ReadObjectPath())
            .ConfigureAwait(false);
    }
}
