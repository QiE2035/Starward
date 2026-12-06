using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.Gacha;
using Starward.Core.Gacha.Genshin;
using Starward.Core.Gacha.StarRail;
using Starward.Core.Gacha.ZZZ;

namespace Starward.Linux.Gacha;

/// <summary>What one wish-history sync did: per-page progress plus the rows it stored.</summary>
public sealed record GachaFetchResult(int Stored, int Requests, IReadOnlyList<long> Uids);


/// <summary>
/// Pulls the wish history through the same page URL the in-game browser uses, paging until an empty page.
/// The endpoint refuses an old <c>authkey</c>, so a stale URL surfaces as <see cref="GachaUrlExpiredException"/>
/// rather than an empty result.
/// </summary>
public sealed class GachaFetchService
{
    private const int PageSize = 20;

    private readonly HttpClient _http;


    public GachaFetchService(HttpMessageHandler? handler = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _http.Timeout = TimeSpan.FromSeconds(30);
    }


    /// <summary>
    /// Asks the API for every wish type in turn. Paging inside one type is the client's own job: it keeps
    /// requesting while a page comes back full, so one call per type means "everything that type has".
    /// </summary>
    public async Task<GachaFetchResult> SyncAsync(GameBiz gameBiz, string gachaUrl, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        GachaLogClient client = gameBiz.Game switch
        {
            "hk4e" => new GenshinGachaClient(_http),
            "hkrpg" => new StarRailGachaClient(_http),
            "nap" => new ZZZGachaClient(_http),
            _ => throw new ArgumentOutOfRangeException(nameof(gameBiz), gameBiz.Value, "no wish-history client for this game"),
        };

        var items = new List<GachaLogItem>();
        int requests = 0;
        foreach (IGachaType gachaType in client.QueryGachaTypes)
        {
            progress?.Report($"正在读取 {gachaType}…");
            IEnumerable<GachaLogItem> batch;
            try
            {
                batch = await client.GetGachaLogAsync(gachaUrl, gachaType, 0, null, null, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsExpiredKey(ex))
            {
                throw new GachaUrlExpiredException(ex);
            }

            requests++;
            items.AddRange(batch ?? []);
        }

        int stored = UigfImporter.Save(gameBiz, items);
        var uids = new List<long>();
        foreach (GachaLogItem item in items)
        {
            if (item.Uid != 0 && !uids.Contains(item.Uid))
            {
                uids.Add(item.Uid);
            }
        }
        return new GachaFetchResult(stored, requests, uids);
    }


    /// <summary>
    /// The API answers a stale key with retcode -101/-110 rather than an HTTP error, and the client wraps that
    /// message; this is the only wording they use, so matching on it is enough to tell "expired" from "offline".
    /// </summary>
    private static bool IsExpiredKey(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current.Message.Contains("authkey", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}


/// <summary>The stored URL's <c>authkey</c> is no longer accepted; the user has to reopen the in-game history page.</summary>
public sealed class GachaUrlExpiredException : Exception
{
    public GachaUrlExpiredException(Exception inner) : base("抽卡链接已失效，请在游戏内重新打开抽卡记录页后再读取一次。", inner)
    {
    }
}
