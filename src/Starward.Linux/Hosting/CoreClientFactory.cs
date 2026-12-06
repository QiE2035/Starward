using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.Hosting;

/// <summary>One game's published version as reported by the HoYoPlay API.</summary>
public sealed record GameVersionInfo(string GameBiz, string DisplayName, string? Version, string? PreDownloadVersion)
{
    public bool HasPreDownload => !string.IsNullOrEmpty(PreDownloadVersion) && PreDownloadVersion != Version;
}

/// <summary>
/// Wires the upstream <see cref="Starward.Core"/> clients with the parameters they need on Linux.
/// </summary>
/// <remarks>
/// The Core clients are platform-neutral (HTTP + JSON), so they are reused verbatim instead of being
/// reimplemented. What differs per platform is only the launcher identity and the HTTP stack, which
/// is what this factory supplies.
/// </remarks>
public static class CoreClientFactory
{
    /// <summary>Launcher ids are the API's own identifiers; inventing one yields retcode -1200.</summary>
    public const string LauncherIdCn = LauncherId.ChinaOfficial;

    public const string LauncherIdGlobal = LauncherId.GlobalOfficial;

    public static HoYoPlayClient CreateHoYoPlayClient(HttpClient? http = null, bool isCn = true)
        => CreateHoYoPlayClient(isCn ? LauncherIdCn : LauncherIdGlobal, isCn ? ServerRegion.miHoYo : ServerRegion.HoYoverse, http);

    public static HoYoPlayClient CreateHoYoPlayClient(string launcherId, ServerRegion region, HttpClient? http = null)
    {
        var client = new HoYoPlayClient(http ?? CreateHttpClient())
        {
            LauncherConfig = new LauncherConfig(launcherId, 1, 0, region),
        };
        return client;
    }

    /// <summary>
    /// The official clients talk to the API over HTTP/2-or-higher with decompression, and the API
    /// rejects requests without a recognizable client.
    /// </summary>
    public static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
        };
        var client = new HttpClient(handler)
        {
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher,
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Starward-Linux/0.1");
        return client;
    }

    /// <summary>
    /// Query published versions for the games requested. Returns an empty list on transport failure:
    /// callers show "unknown" rather than an error page.
    /// </summary>
    public static async Task<IReadOnlyList<GameVersionInfo>> GetVersionsAsync(
        HoYoPlayClient client,
        IEnumerable<GameId> gameIds,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var packages = await client.GetGamePackageAsync(gameIds, cancellationToken).ConfigureAwait(false);
            return packages
                .Select(p => new GameVersionInfo(
                    p.GameId.GameBiz.Value,
                    DisplayName(p.GameId.GameBiz.Value),
                    p.Main?.Major?.Version,
                    p.PreDownload?.Major?.Version))
                .ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return [];
        }
    }

    private static string DisplayName(string gameBiz) => gameBiz switch
    {
        GameBiz.hk4e_cn or GameBiz.hk4e_global => "原神",
        GameBiz.hkrpg_cn or GameBiz.hkrpg_global => "崩坏：星穹铁道",
        GameBiz.nap_cn or GameBiz.nap_global => "绝区零",
        GameBiz.bh3_cn or GameBiz.bh3_global => "崩坏3",
        _ => gameBiz,
    };
}
