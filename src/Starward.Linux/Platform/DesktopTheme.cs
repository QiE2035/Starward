// DesktopTheme —— 读出桌面环境的明暗偏好。
//
// 负责：回答「系统当前偏好深色吗」，数据来自 XDG 桌面门户的 org.freedesktop.appearance color-scheme。
// 不负责：应用自身的主题（上游 App 构造里固定请求 Dark，这里只用于需要跟随系统的个别窗口）。
// 更新时机：桌面偏好读取方式变化时。
//
// 走门户而不是直接读 GTK 配置：门户是有规范的接口（freedesktop），GNOME/KDE 都会写入，
// 而 GTK 配置文件的位置与格式随版本变化。读取用 `gdbus`——门户的同步调用在 .NET 侧只能靠
// 阻塞等待，而这里每进程只问一次（结果缓存），属非热路径。

namespace Starward.Linux.Platform;

/// <summary>桌面环境的明暗偏好。</summary>
public static class DesktopTheme
{

    private static readonly Lazy<bool> _prefersDark = new(ReadPrefersDark, isThreadSafe: true);


    /// <summary>系统是否偏好深色主题。读不到时按深色处理，与上游 <c>App</c> 请求的主题一致。</summary>
    public static bool PrefersDark => _prefersDark.Value;



    private static bool ReadPrefersDark()
    {
        try
        {
            using var process = global::System.Diagnostics.Process.Start(new global::System.Diagnostics.ProcessStartInfo("gdbus")
            {
                ArgumentList =
                {
                    "call", "--session",
                    "--dest", "org.freedesktop.portal.Desktop",
                    "--object-path", "/org/freedesktop/portal/desktop",
                    "--method", "org.freedesktop.portal.Settings.Read",
                    "org.freedesktop.appearance", "color-scheme",
                },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (process is null)
            {
                return true;
            }
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(2000);
            // 门户返回形如 `(<<uint32 1>>,)`：0 未指定、1 偏好深色、2 偏好浅色。
            if (output.Contains("uint32 2"))
            {
                return false;
            }
            return true;
        }
        catch
        {
            return true;
        }
    }

}
