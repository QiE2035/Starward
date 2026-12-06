using System.Diagnostics;
using Tmds.DBus.Protocol;

namespace Starward.Linux.Tray;

/// <summary>
/// 把 <see cref="StatusNotifierItemHost"/> 注册到当前会话总线（StatusNotifierWatcher）。
/// 纯托管实现，不启动任何外部进程。
/// </summary>
public sealed class TrayService : IAsyncDisposable
{
    private readonly DBusConnection _connection;
    private readonly StatusNotifierItemHost _host;
    private readonly DbusMenuHost? _menu;
    private bool _disposed;

    private TrayService(DBusConnection connection, StatusNotifierItemHost host, DbusMenuHost? menu, string serviceName, bool registered)
    {
        _connection = connection;
        _host = host;
        _menu = menu;
        ServiceName = serviceName;
        IsRegistered = registered;
    }

    public string ServiceName { get; }

    /// <summary>是否成功通知到 StatusNotifierWatcher（无桌面的 Xvfb 会话里通常为 false）。</summary>
    public bool IsRegistered { get; }

    public StatusNotifierItemHost Host => _host;

    /// <summary>The right-click menu, when one was supplied; null means the item has no menu.</summary>
    public DbusMenuHost? Menu => _menu;

    /// <summary>Raised with the action name of the clicked menu row.</summary>
    public event EventHandler<string>? MenuActionInvoked
    {
        add { if (_menu is not null) _menu.ActionInvoked += value; }
        remove { if (_menu is not null) _menu.ActionInvoked -= value; }
    }

    public event EventHandler? Activated
    {
        add => _host.Activated += value;
        remove => _host.Activated -= value;
    }

    public event EventHandler? ContextMenuRequested
    {
        add => _host.ContextMenuRequested += value;
        remove => _host.ContextMenuRequested -= value;
    }

    public static string GetServiceName(int processId) => $"org.kde.StatusNotifierItem-{processId}-1";

    public static async Task<TrayService> StartAsync(TrayItemInfo? info = null, IReadOnlyList<MenuItem>? menu = null, CancellationToken cancellationToken = default)
    {
        var connection = new DBusConnection(DBusAddress.Session);
        await connection.ConnectAsync().ConfigureAwait(false);

        string serviceName = GetServiceName(Environment.ProcessId);
        await connection.RequestNameAsync(serviceName, new RequestNameOptions()).ConfigureAwait(false);

        TrayItemInfo item = info ?? TrayItemInfo.Default;
        var host = new StatusNotifierItemHost(item);
        connection.AddMethodHandler(host);

        DbusMenuHost? menuHost = null;
        if (menu is { Count: > 0 })
        {
            menuHost = new DbusMenuHost(menu, item.MenuPath);
            connection.AddMethodHandler(menuHost);
        }

        bool registered = false;
        try
        {
            await connection.CallMethodAsync(BuildRegisterMessage(connection, serviceName)).ConfigureAwait(false);
            registered = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[tray] StatusNotifierWatcher unavailable: {ex.Message}");
        }

        return new TrayService(connection, host, menuHost, serviceName, registered);
    }

    private static MessageBuffer BuildRegisterMessage(DBusConnection connection, string serviceName)
    {
        using MessageWriter writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            "org.kde.StatusNotifierWatcher",
            "/StatusNotifierWatcher",
            "org.kde.StatusNotifierWatcher",
            "RegisterStatusNotifierItem",
            "s",
            MessageFlags.None);
        writer.WriteString(serviceName);
        return writer.CreateMessage();
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _connection.RemoveMethodHandler(_host.Path);
        if (_menu is not null)
        {
            _connection.RemoveMethodHandler(_menu.Path);
        }
        _connection.Dispose();
        return ValueTask.CompletedTask;
    }
}
