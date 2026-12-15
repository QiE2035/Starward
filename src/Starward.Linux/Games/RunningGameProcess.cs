// Linux 下的游戏进程查询：给上游 GameLauncherService.GetGameProcessAsync / IsProcessPending 提供
// 不依赖 Windows API 的唯一实现。
//
// 负责什么：按可执行文件名在 /proc 里找到正在运行的游戏进程（Wine/Proton 进程的 comm 会被内核截断到
//            15 字符，长 exe 名不能直接用 Process.GetProcessesByName），并判断进程是否处于挂起/停止状态。
// 不负责什么：启动游戏、把进程归到 prefix（那是 GameLaunchService / PrefixProcesses 的事）。
// 何时更新：Wine 改变进程名/cmdline 形态，或游戏 exe 命名规则变化时。

using System.Diagnostics;
using System.Text;

namespace Starward.Linux.Games;

public static class RunningGameProcess
{
    private const int CommLength = 15;

    /// <summary>
    /// 查找指定 exe 在当前会话中正在运行且未挂起的进程；找不到返回 null。
    /// 同名进程有多个时取启动时间最早的那个（游戏主进程；崩溃处理器等通常更晚出现）。
    /// </summary>
    public static System.Diagnostics.Process? Find(string exeName, int sessionId)
    {
        if (string.IsNullOrWhiteSpace(exeName))
        {
            return null;
        }

        string wanted = Path.GetFileName(exeName);
        int? bestPid = null;
        DateTime bestStart = DateTime.MaxValue;

        foreach (var directory in EnumerateProcDirectories("/proc"))
        {
            string name = Path.GetFileName(directory);
            if (name.Length == 0 || !name.All(char.IsAsciiDigit) || !int.TryParse(name, out int pid))
            {
                continue;
            }

            if (!Matches(pid, wanted, "/proc"))
            {
                continue;
            }

            try
            {
                var process = System.Diagnostics.Process.GetProcessById(pid);
                if (process.SessionId != sessionId || IsStopped(pid))
                {
                    continue;
                }

                DateTime start = process.StartTime;
                if (start < bestStart)
                {
                    bestStart = start;
                    bestPid = pid;
                }
            }
            catch
            {
                // 进程在扫描过程中退出、或无权限读取，跳过它继续找。
            }
        }

        if (bestPid is int id)
        {
            try
            {
                return System.Diagnostics.Process.GetProcessById(id);
            }
            catch
            {
            }
        }

        return null;
    }

    /// <summary>
    /// 进程是否处于挂起（stopped/traced）状态。读 /proc/&lt;pid&gt;/stat 的 state 字段：
    /// T = stopped, t = tracing stop。读不到或进程已退出时返回 false。
    /// </summary>
    public static bool IsStopped(int pid, string procRoot = "/proc")
    {
        try
        {
            string stat = File.ReadAllText(Path.Combine(procRoot, pid.ToString(), "stat"));
            // comm 字段可能带空格和括号，从最后一个 ')' 之后开始才是 state。
            int close = stat.LastIndexOf(')');
            if (close < 0 || close + 2 >= stat.Length)
            {
                return false;
            }

            char state = stat[close + 2];
            return state is 'T' or 't';
        }
        catch
        {
            return false;
        }
    }

    private static IEnumerable<string> EnumerateProcDirectories(string procRoot)
    {
        try
        {
            return Directory.EnumerateDirectories(procRoot);
        }
        catch
        {
            return [];
        }
    }

    internal static bool Matches(int pid, string wanted, string procRoot = "/proc")
    {
        string directory = Path.Combine(procRoot, pid.ToString());

        // /proc/<pid>/comm 是内核截断到 15 字符的进程名（Wine 会把游戏 exe 名写进去）。
        try
        {
            string comm = File.ReadAllText(Path.Combine(directory, "comm")).TrimEnd('\n');
            if (comm.Length > 0)
            {
                if (string.Equals(comm, wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // 长 exe 名被截断：comm 是 wanted 的前 15 个字符。
                if (comm.Length == CommLength && wanted.Length > CommLength
                    && wanted.StartsWith(comm, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        // cmdline 兜底：Wine 进程的第一个参数通常是 exe 的完整/相对路径（Z:\...\Game.exe）。
        try
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(directory, "cmdline"));
            if (bytes.Length > 0)
            {
                string[] args = Encoding.UTF8.GetString(bytes).TrimEnd('\0').Split('\0');
                if (args.Length > 0)
                {
                    string arg = args[0].Replace('\\', '/');
                    string baseName = arg[(arg.LastIndexOf('/') + 1)..];
                    if (string.Equals(baseName, wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
        }

        return false;
    }
}
