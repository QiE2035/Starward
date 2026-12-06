using Starward.Core;

namespace Starward.Linux.Games;

/// <summary>
/// The cloud-game side of a game card: is a cloud client running, and where do you get one.
/// </summary>
/// <remarks>
/// Windows looks for a process by its display name (<c>Genshin Impact Cloud Game</c>) in the current
/// session. Linux has no such client — the vendor ships a browser page instead — so detection scans
/// <c>/proc</c> for the same names, which can only match a compat-layer process and is therefore a
/// best-effort answer rather than a promise.
/// </remarks>
public static class CloudGameService
{
    private const string CloudRoot = "https://ys.mihoyo.com/cloud/";

    /// <summary>Process name per game, exactly as the Windows client names itself.</summary>
    private static readonly Dictionary<string, string> ProcessNames = new(StringComparer.Ordinal)
    {
        [GameBiz.hk4e_cn] = "Genshin Impact Cloud Game",
        [GameBiz.hk4e_global] = "Genshin Impact Cloud",
        [GameBiz.nap_cn] = "Zenless Zone Zero Cloud",
    };

    /// <summary>Where to send someone who wants the cloud client, or null when the game has none.</summary>
    public static string? GetDownloadUrl(string gameBiz) => gameBiz switch
    {
        GameBiz.hk4e_cn => CloudRoot + "#/download",
        GameBiz.hk4e_global => "https://cloudgenshin.hoyoverse.com/",
        GameBiz.nap_cn => "https://zzz.mihoyo.com/cloud-feat/",
        _ => null,
    };

    /// <summary>
    /// Whether a cloud client for this game is running in this session. Reads
    /// <c>/proc/&lt;pid&gt;/comm</c>, which is truncated to 15 characters by the kernel, so matching is
    /// by prefix.
    /// </summary>
    public static bool IsRunning(string gameBiz) => FindProcessId(gameBiz) is not null;

    public static int? FindProcessId(string gameBiz)
    {
        if (!ProcessNames.TryGetValue(gameBiz, out var name))
        {
            return null;
        }

        var prefix = name.Length > 15 ? name[..15] : name;
        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            var comm = Path.Combine(directory, "comm");
            string actual;
            try
            {
                actual = File.ReadAllText(comm).TrimEnd('\n');
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (actual.StartsWith(prefix, StringComparison.Ordinal))
            {
                return int.TryParse(Path.GetFileName(directory), out var pid) ? pid : null;
            }
        }

        return null;
    }
}
