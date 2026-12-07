// AppLifecycle —— 让上游代码在 Linux 上请求「退出整个应用」。
//
// 负责：把上游 `App.Exit()` 的语义转成一次请求，由持有窗口与托盘的一方真正执行退出。
// 不负责：窗口/托盘的清理顺序（那是 Starward.LinuxApp.App 的事）。
// 更新时机：上游出现新的全局退出入口时。
//
// 为什么需要：上游 `Features/ViewHost/MainWindow.xaml.cs` 的关闭逻辑调 `App.Current.Exit()`，
// 而 Linux 上的 `Application.Current` 不是上游那个 `App` 类（它由本移植的 head 持有），
// 所以用事件解耦：上游只表达意图，head 决定怎么退。

using System;

namespace Starward.Linux.Platform;

/// <summary>跨层退出请求。</summary>
public static class AppLifecycle
{

    /// <summary>上游请求退出应用。head 订阅后负责关闭窗口、注销托盘并结束进程。</summary>
    public static event Action? ExitRequested;


    /// <summary>由上游调用；没有订阅者时直接结束进程，避免「点了退出没反应」。</summary>
    public static void RequestExit()
    {
        Action? handlers = ExitRequested;
        if (handlers is null)
        {
            Environment.Exit(0);
            return;
        }
        handlers.Invoke();
    }

}
