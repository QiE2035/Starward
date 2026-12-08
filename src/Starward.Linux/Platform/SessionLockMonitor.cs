using System;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace Starward.Linux.Platform;

/// <summary>
/// 负责什么：把「桌面会话被锁定」这件事从 D-Bus 送到应用层，替代 Windows 的
/// <c>WTSRegisterSessionNotification</c>（上游 `MainWindow.xaml.cs` 里只跳过调用，信号由这里补）。
/// 不负责什么：不做挂起/恢复、不监听电源事件、不判断窗口状态。
/// 何时更新：更换信号源（login1 → 别的契约）或上游改消息类型时。
/// </summary>
public static class SessionLockMonitor
{
    /// <summary>会话锁定（锁屏）。</summary>
    public static event EventHandler? Locked;

    /// <summary>会话解锁。</summary>
    public static event EventHandler? Unlocked;

    /// <summary>
    /// 开始监听。多次调用安全，只有第一次会建立连接；任何失败都只记一行 stderr，绝不让启动路径抛异常
    /// （锁屏信号缺失只会让视频背景多播一会儿，不影响功能）。
    /// </summary>
    public static Task StartAsync() => LazyStart.Value;

    private static readonly Lazy<Task> LazyStart = new(ConnectAsync, LazyThreadSafetyMode.ExecutionAndPublication);

    private static async Task ConnectAsync()
    {
        DBusConnection connection;
        try
        {
            connection = new DBusConnection(DBusAddress.Session);
            await connection.ConnectAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[session] cannot open the session bus: {ex.Message}");
            return;
        }

        // login1 的 Lock/Unlock 是 loginctl lock-session 及其上游（GDM、KDE、swaylock 的锁屏脚本）
        // 都会发出的契约信号；不去轮询、不去猜合成器实现。
        foreach ((string member, bool locked) in new[] { ("Lock", true), ("Unlock", false) })
        {
            var rule = new MatchRule
            {
                Type = MessageType.Signal,
                Interface = "org.freedesktop.login1.Manager",
                Member = member,
            };
            try
            {
                await connection.AddMatchAsync(rule, _ =>
                {
                    if (locked)
                    {
                        Locked?.Invoke(null, EventArgs.Empty);
                    }
                    else
                    {
                        Unlocked?.Invoke(null, EventArgs.Empty);
                    }
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[session] cannot watch {member}: {ex.Message}");
                return;
            }
        }
    }
}
