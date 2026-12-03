using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Starward.Linux.Interop;

/// <summary>
/// Linux single-instance guard built on a Unix domain socket in XDG_RUNTIME_DIR.
/// No external process is started: the first instance listens, later instances
/// forward their command line and exit.
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    private readonly string _socketPath;
    private readonly UnixDomainSocketEndPoint _endPoint;
    private Socket? _listener;
    private CancellationTokenSource? _cts;
    private bool _disposed;

    public SingleInstanceService(string appId, string? socketPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        _socketPath = socketPath ?? DefaultSocketPath(appId);
        _endPoint = new UnixDomainSocketEndPoint(_socketPath);
    }

    /// <summary>Raised on the owning instance when another instance forwards arguments.</summary>
    public event Action<string[]>? SecondInstance;

    public string SocketPath => _socketPath;

    public static string DefaultSocketPath(string appId)
    {
        string runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir
            ? dir
            : Path.Combine(Path.GetTempPath(), $"starward-{Environment.UserName}");
        return Path.Combine(runtime, $"{appId}.sock");
    }

    /// <summary>
    /// Tries to become the single instance. Returns true when this process owns the
    /// socket; false when another instance is already running and received the args.
    /// </summary>
    public bool TryStart(IReadOnlyList<string> args)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (TryForward(args))
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_socketPath)!);
        TryDeleteStaleSocket();

        _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listener.Bind(_endPoint);
        _listener.Listen(8);
        _cts = new CancellationTokenSource();
        _ = AcceptLoopAsync(_listener, _cts.Token);
        return true;
    }

    private bool TryForward(IReadOnlyList<string> args)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(_endPoint);
            using var stream = new NetworkStream(socket, ownsSocket: false);
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(args.ToArray());
            Span<byte> length = stackalloc byte[4];
            BitConverter.TryWriteBytes(length, payload.Length);
            stream.Write(length);
            stream.Write(payload);
            stream.Flush();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private void TryDeleteStaleSocket()
    {
        try
        {
            if (File.Exists(_socketPath))
            {
                File.Delete(_socketPath);
            }
        }
        catch (IOException)
        {
            // A live listener will fail the bind below; nothing else to do.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private async Task AcceptLoopAsync(Socket listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            Socket accepted;
            try
            {
                accepted = await listener.AcceptAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                continue;
            }

            _ = HandleClientAsync(accepted, cancellationToken);
        }
    }

    private async Task HandleClientAsync(Socket socket, CancellationToken cancellationToken)
    {
        using (socket)
        {
            try
            {
                await using var stream = new NetworkStream(socket, ownsSocket: false);
                byte[] length = new byte[4];
                await stream.ReadExactlyAsync(length, cancellationToken).ConfigureAwait(false);
                int size = BitConverter.ToInt32(length);
                if (size is <= 0 or > 1_048_576)
                {
                    return;
                }

                byte[] payload = new byte[size];
                await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
                string[]? forwarded = JsonSerializer.Deserialize<string[]>(payload);
                if (forwarded is not null)
                {
                    SecondInstance?.Invoke(forwarded);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or JsonException or OperationCanceledException)
            {
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts?.Cancel();
        _listener?.Dispose();
        _cts?.Dispose();
        try
        {
            File.Delete(_socketPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
