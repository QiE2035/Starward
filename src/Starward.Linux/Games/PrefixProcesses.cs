// PrefixProcesses: 某个 Wine 前缀下现在还有哪些进程在跑。
//
// 负责：把 /proc 快照按前缀归组。归属判据是进程环境里的 WINEPREFIX、以及 Proton 的
//       STEAM_COMPAT_DATA_PATH（它的孩子 pfx 才是前缀）；STARWARD_WINE_PREFIX 作为我们自己
//       将来可能导出的变量一并识别。纯函数 + 可注入的 IProcessSource，测试不碰真机。
// 不负责：启动/结束进程、观测游戏是否真的起来（那是 ProcessWatcher），也不决定冲突时是等待还是拒绝。
// 何时更新：Proton 换掉这两个变量名，或我们真的开始导出 STARWARD_WINE_PREFIX 时。

using Starward.Linux.Runtime;

namespace Starward.Linux.Games;

/// <summary>一个属于某前缀的活进程。</summary>
public sealed record PrefixProcess(int Pid, string Executable)
{
    public override string ToString() => $"{Pid} ({Path.GetFileName(Executable)})";
}


/// <summary>
/// 前缀占用情况，按前缀目录归组。启动前用它回答「这个 prefix 是不是已经有进程组在跑」。
/// </summary>
public static class PrefixProcesses
{
    /// <summary>我们自己可能导出的前缀变量（目前未导出，留作识别入口）。</summary>
    public const string PrefixVariable = "STARWARD_WINE_PREFIX";


    /// <summary>当前 /proc 里属于 <paramref name="winePrefix"/> 的进程，按 pid 升序。</summary>
    public static IReadOnlyList<PrefixProcess> Find(string winePrefix, IProcessSource? source = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);
        source ??= new ProcFsProcessSource();
        return Find(source.Snapshot(), winePrefix);
    }


    /// <summary>纯函数版本：给定进程快照，挑出属于该前缀的那些。</summary>
    public static IReadOnlyList<PrefixProcess> Find(IEnumerable<RawProcess> processes, string winePrefix)
    {
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);

        string wanted = Normalize(winePrefix, isPrefix: true);
        return processes
            .Where(x => Belongs(x.Environment, wanted))
            .OrderBy(static x => x.Pid)
            .Select(static x => new PrefixProcess(x.Pid, x.Arguments.Count > 0 ? x.Arguments[0] : string.Empty))
            .ToArray();
    }


    private static bool Belongs(IReadOnlyDictionary<string, string> environment, string wanted)
    {
        if (environment.TryGetValue("WINEPREFIX", out var direct) && Normalize(direct, isPrefix: true) == wanted)
        {
            return true;
        }
        if (environment.TryGetValue("STEAM_COMPAT_DATA_PATH", out var compat) && !string.IsNullOrWhiteSpace(compat))
        {
            // Proton：STEAM_COMPAT_DATA_PATH 是 compatdata，前缀是它下面的 pfx
            if (Normalize(Path.Combine(compat, "pfx"), isPrefix: true) == wanted)
            {
                return true;
            }
            // 兜底：有人把这层路径直接当 prefix 用
            if (Normalize(compat, isPrefix: true) == wanted)
            {
                return true;
            }
        }
        if (environment.TryGetValue(PrefixVariable, out var ours) && Normalize(ours, isPrefix: true) == wanted)
        {
            return true;
        }
        return false;
    }


    /// <summary>
    /// 去尾斜线、去掉多余的 <c>/./</c>；<paramref name="isPrefix"/> 为真时顺带展开符号链接，
    /// 因为 Proton 建的 pfx 可能经软链进入。
    /// </summary>
    internal static string Normalize(string path, bool isPrefix = false)
    {
        string full;
        try
        {
            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path.TrimEnd('/');
        }
        if (isPrefix)
        {
            try
            {
                var resolved = new DirectoryInfo(full).ResolveLinkTarget(returnFinalTarget: true);
                if (resolved is not null)
                {
                    full = Path.TrimEndingDirectorySeparator(resolved.FullName);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 解析不了就用原路径比较
            }
        }
        return full;
    }
}
