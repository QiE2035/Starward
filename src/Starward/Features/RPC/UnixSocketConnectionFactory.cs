using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.RPC;

internal class UnixSocketConnectionFactory
{
    private const int MaxAttempts = 10;
    private const int RetryDelayMilliseconds = 50;

    private readonly string socketPath;

    public UnixSocketConnectionFactory(string socketPath)
    {
        this.socketPath = socketPath;
    }

    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext _, CancellationToken cancellationToken = default)
    {
        var endpoint = new UnixDomainSocketEndPoint(socketPath);
        for (int attempt = 1; ; attempt++)
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                await socket.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException) when (attempt < MaxAttempts && !cancellationToken.IsCancellationRequested)
            {
                socket.Dispose();
                await Task.Delay(RetryDelayMilliseconds, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }

}
