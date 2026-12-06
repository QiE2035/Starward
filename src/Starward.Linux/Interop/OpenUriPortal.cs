using Tmds.DBus.Protocol;

namespace Starward.Linux.Interop;

/// <summary>
/// Opens a URI in the user's browser through <c>org.freedesktop.portal.OpenURI</c>.
/// </summary>
/// <remarks>
/// The portal is the contract: it goes through the sandbox-aware desktop portal, respects the user's
/// default browser, and needs no distribution-specific launcher binary. Calling <c>xdg-open</c>
/// would spawn a process and give us nothing the portal does not already provide.
/// </remarks>
public static class OpenUriPortal
{
    public const string Service = "org.freedesktop.portal.Desktop";
    public const string ObjectPath = "/org/freedesktop/portal/desktop";
    public const string OpenUriInterface = "org.freedesktop.portal.OpenURI";
    public const string RequestInterface = "org.freedesktop.portal.Request";

    /// <summary>Portal reply code for "accepted".</summary>
    public const uint ResponseSuccess = 0;

    /// <summary>Request object path per the portal contract.</summary>
    public static string BuildRequestPath(string uniqueName, string handleToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(uniqueName);
        ArgumentException.ThrowIfNullOrEmpty(handleToken);
        var sender = uniqueName.StartsWith(':') ? uniqueName[1..] : uniqueName;
        return $"{ObjectPath}/request/{sender.Replace('.', '_')}/{handleToken}";
    }

    /// <summary>Build the <c>a{sv}</c> options for <c>OpenURI</c>.</summary>
    public static Dictionary<string, VariantValue> BuildOptions(string handleToken) => new()
    {
        ["handle_token"] = VariantValue.String(handleToken),
        ["ask"] = VariantValue.Bool(false),
    };

    /// <summary>
    /// Ask the portal to open <paramref name="uri"/>. Returns the portal reply code (0 = opened);
    /// the call itself succeeds even when the user declines, so the code is the result.
    /// </summary>
    public static async Task<uint> OpenAsync(
        DBusConnection connection,
        string uri,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(uri);

        var uniqueName = connection.UniqueName ?? throw new InvalidOperationException("The connection has no unique name yet.");
        var token = "starward_" + Guid.NewGuid().ToString("N")[..12];
        var requestPath = BuildRequestPath(uniqueName, token);

        var completion = new TaskCompletionSource<uint>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = await connection.WatchSignalAsync(
            sender: null,
            path: requestPath,
            @interface: RequestInterface,
            signal: "Response",
            reader: static (message, _) => message.GetBodyReader().ReadUInt32(),
            handler: (Exception? error, uint value) =>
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

        await CallOpenUriAsync(connection, uri, token, cancellationToken).ConfigureAwait(false);

        using (registration)
        {
            var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout ?? TimeSpan.FromSeconds(30));
            using (timeoutSource.Token.Register(() => completion.TrySetCanceled(timeoutSource.Token)))
            {
                return await completion.Task.ConfigureAwait(false);
            }
        }
    }

    private static async Task CallOpenUriAsync(DBusConnection connection, string uri, string token, CancellationToken cancellationToken)
    {
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            destination: Service,
            path: ObjectPath,
            @interface: OpenUriInterface,
            member: "OpenURI",
            signature: "ssa{sv}");

        writer.WriteString(string.Empty);
        writer.WriteString(uri);
        writer.WriteDictionary(BuildOptions(token));
        await connection.CallMethodAsync(writer.CreateMessage(), static (reply, _) => reply.GetBodyReader().ReadObjectPath())
            .ConfigureAwait(false);
    }
}
