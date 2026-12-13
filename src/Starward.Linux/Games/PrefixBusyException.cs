// PrefixBusyException: 「这个前缀已经有进程组在跑」的信号。
//
// 负责：携带前缀目录与占用进程，把消息写成用户能照着做的一句话；上层（InAppToast）直接显示 Message。
// 不负责：决定等还是拦 —— 抛给调用方，由它提示用户先关掉已在运行的实例。
// 何时更新：同类启动限制（比如同一个 prefix 的安装任务）也要复用时，改成更通用的冲突异常。

namespace Starward.Linux.Games;

/// <summary>
/// 已有进程组占用同一个 Wine 前缀，拒绝第二次启动。反作弊不放行同 prefix 的并发启动，静默并发
/// 的结果是后启动的那个直接失败，所以这里把它变成一次可见的拒绝。
/// </summary>
public sealed class PrefixBusyException : InvalidOperationException
{
    public PrefixBusyException(string winePrefix, IReadOnlyList<PrefixProcess> processes)
        : base(BuildMessage(winePrefix, processes))
    {
        WinePrefix = winePrefix;
        Processes = processes;
    }

    /// <summary>被占用的前缀目录（<c>…/pfx</c>）。</summary>
    public string WinePrefix { get; }

    /// <summary>占用它的进程，按 pid 升序。</summary>
    public IReadOnlyList<PrefixProcess> Processes { get; }


    private static string BuildMessage(string winePrefix, IReadOnlyList<PrefixProcess> processes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);
        ArgumentNullException.ThrowIfNull(processes);

        string names = string.Join(", ", processes.Take(5));
        if (processes.Count > 5)
        {
            names += $", … 共 {processes.Count} 个";
        }
        return $"同一个 Wine 前缀（{winePrefix}）下已经有进程在运行：{names}。"
            + "反作弊不允许同一个前缀再启动一次，先退出已在运行的游戏再启动。";
    }
}
