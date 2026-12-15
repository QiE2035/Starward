using Grpc.Core;
using Grpc.Net.Client;
using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Starward.Features.RPC;

internal static class RpcService
{

    public const string StartupMagic = "zb8L3ShgFjeyDxeA";

    /// <summary>
    /// Per-session Unix domain socket shared by the UI process and the RPC process.
    /// </summary>
    public static string SocketPath => field ??= CreateSocketPath();

    public static string Authorization => field ??= RandomNumberGenerator.GetHexString(16);


    private static string CreateSocketPath()
    {
        string? runtimeDirectory = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        string directory;
        if (!string.IsNullOrEmpty(runtimeDirectory) && Directory.Exists(runtimeDirectory))
        {
            directory = Path.Combine(runtimeDirectory, "starward");
        }
        else
        {
            directory = Path.Combine(Path.GetTempPath(), $"starward-{Environment.UserName}");
        }
        Directory.CreateDirectory(directory);
        try
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Starward.Linux.Logger.Error(ex, $"Failed to restrict RPC socket directory {directory}");
        }
        string version = string.Concat(AppConfig.AppVersion.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        return Path.Combine(directory, $"rpc-{Process.GetCurrentProcess().SessionId}-{version}.sock");
    }


    public static bool CheckRpcServerRunning()
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(SocketPath));
            return true;
        }
        catch
        {
            return false;
        }
    }



    //public static async Task<RpcServerInfo> GetRpcServerInfoAsync(DateTime deadline)
    //{
    //    var client = CreateRpcClient<Env.EnvClient>();
    //    return await client.GetRpcServerInfoAsync(new EmptyMessage(), deadline: deadline);
    //}




    /// <summary>
    /// 确保 RPC 服务已启动；启动失败或等待超时返回 false。
    /// </summary>
    /// <returns></returns>
    public static async Task<bool> EnsureRpcServerRunningAsync()
    {
        if (CheckRpcServerRunning())
        {
            return true;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = AppConfig.StarwardExecutePath,
                UseShellExecute = false,
                CreateNoWindow = true,
                Arguments = $"rpc {StartupMagic} {Environment.ProcessId} {Authorization}",
            });
        }
        catch (Exception ex)
        {
            Starward.Linux.Logger.Error(ex, "Failed to start Starward RPC");
            return false;
        }

        return await WaitForRpcServerAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
    }


    private static async Task<bool> WaitForRpcServerAsync(TimeSpan timeout)
    {
        long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (Environment.TickCount64 < deadline)
        {
            if (CheckRpcServerRunning())
            {
                return true;
            }
            await Task.Delay(50).ConfigureAwait(false);
        }
        return CheckRpcServerRunning();
    }



    private static GrpcChannel CreateChannel()
    {
        var connectionFactory = new UnixSocketConnectionFactory(SocketPath);
        var httpClient = new HttpClient(new SocketsHttpHandler
        {
            ConnectCallback = connectionFactory.ConnectAsync,
            // 防止因为系统代理无法建立连接
            UseProxy = false,
        }, true);
        httpClient.DefaultRequestHeaders.Add("Authorization", Authorization);
        return GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpClient = httpClient,
        });
    }




    public static T CreateRpcClient<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>() where T : ClientBase<T>
    {
        return (T)Activator.CreateInstance(typeof(T), CreateChannel())!;
    }




}
