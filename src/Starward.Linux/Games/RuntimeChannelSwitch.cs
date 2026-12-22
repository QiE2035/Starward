// RuntimeChannelSwitch：运行期切换官服 / B 服（只改 config.ini 的 channel）。
//
// 负责：判断游戏是否支持切换、读取当前 channel、在游戏未运行时执行切换并报告是否需要渠道 SDK 提示。
// 不负责：界面确认流程、客户端安装或 prefix 重建（见 docs/linux-port/ui-spec.md §4）。
// 何时更新：支持 B 服客户端的游戏清单或切换模型变化时。

using Starward.Core;

namespace Starward.Linux.Games;

/// <summary>一次运行期区服切换的结果。</summary>
public sealed record RuntimeChannelSwitchResult(ChannelChange Change, bool NeedsChannelSdk);

public static class RuntimeChannelSwitch
{
    public const int OfficialChannel = 1;

    public const int BilibiliChannel = 14;

    /// <summary>当前提供 B 服客户端、可以在运行期改 channel 的国服游戏。</summary>
    public static bool Supports(GameBiz gameBiz) =>
        gameBiz.Value is "hk4e_cn" or "hk4e_bilibili" or "hkrpg_cn" or "hkrpg_bilibili" or "nap_cn" or "nap_bilibili";

    public static int? ReadChannel(string installDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);
        string path = Path.Combine(installDirectory, "config.ini");
        return File.Exists(path) ? GameConfigIni.ReadChannel(path) : null;
    }

    /// <summary>
    /// 只改 <c>config.ini</c> 的 <c>channel</c> 一行；同 prefix 仍有进程时拒绝切换。
    /// 官服 → B 服且配置缺少 <c>sdk_version</c> 时，返回 <see cref="RuntimeChannelSwitchResult.NeedsChannelSdk"/> 供界面提示安装 B 服客户端。
    /// </summary>
    public static RuntimeChannelSwitchResult Switch(
        GameBiz gameBiz,
        string installDirectory,
        int targetChannel,
        string prefixesRoot,
        DateTimeOffset? timestamp = null,
        Func<string, IReadOnlyList<PrefixProcess>>? findProcesses = null)
    {
        if (!Supports(gameBiz))
        {
            throw new NotSupportedException($"当前游戏（{gameBiz.Value}）不支持在运行期切换官服/B 服。");
        }
        if (targetChannel is not (OfficialChannel or BilibiliChannel))
        {
            throw new ArgumentOutOfRangeException(nameof(targetChannel), targetChannel, "目标 channel 只能是 1（官服）或 14（B 服）。");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefixesRoot);

        string configPath = Path.Combine(installDirectory, "config.ini");
        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException("游戏目录下没有 config.ini，无法切换区服。", configPath);
        }

        int? current = GameConfigIni.ReadChannel(configPath);
        if (current is null)
        {
            throw new InvalidDataException("config.ini 的 [General] 中没有可读取的 channel。");
        }
        if (current.Value == targetChannel)
        {
            throw new InvalidOperationException("当前已经是目标区服，无需切换。");
        }

        string prefixDirectory = Path.Combine(prefixesRoot, GamePrefixName.For(gameBiz));
        var running = (findProcesses ?? (prefix => PrefixProcesses.Find(prefix)))(prefixDirectory);
        if (running.Count > 0)
        {
            throw new InvalidOperationException($"该游戏正在运行（{running[0]}），请先退出游戏再切换区服。");
        }

        string? sdkVersion = GameConfigIni.ReadValue(configPath, "General", "sdk_version");
        ChannelChange change = GameConfigIni.SetChannel(configPath, targetChannel, timestamp);
        bool needsSdk = targetChannel == BilibiliChannel && string.IsNullOrWhiteSpace(sdkVersion);
        return new RuntimeChannelSwitchResult(change, needsSdk);
    }
}
