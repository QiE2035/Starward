using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;

namespace Starward.Linux.Gacha;

/// <summary>
/// One pool of one account: how many pulls it holds and what came out of them.
/// </summary>
/// <param name="Uid">Account the pulls belong to.</param>
/// <param name="GachaType">Pool id as the game reports it (100/200/301/… for Genshin, 1/2/11/12 for the others).</param>
public sealed record GachaBucket(long Uid, int GachaType, int Total, int FiveStar, int FourStar)
{
    /// <summary>Pulls per five-star, or null while the pool has none.</summary>
    public double? PullsPerFiveStar => FiveStar > 0 ? (double)Total / FiveStar : null;
}


/// <summary>
/// Aggregate of the local gacha tables: per-account, per-pool counters.
/// </summary>
/// <remarks>
/// The tables are written by <see cref="UigfImporter"/> and by the log fetcher; this type only reads them, so it
/// answers "what is in the database" without touching the game or the network. Pools are kept apart because a
/// pity counter means nothing across banners.
/// </remarks>
public sealed class GachaSummary
{
    public GachaSummary(IReadOnlyList<GachaBucket> buckets)
    {
        Buckets = buckets;
    }

    public IReadOnlyList<GachaBucket> Buckets { get; }

    public IReadOnlyList<long> Uids => Buckets.Select(x => x.Uid).Distinct().OrderBy(x => x).ToList();

    public int Total => Buckets.Sum(x => x.Total);

    public int FiveStar => Buckets.Sum(x => x.FiveStar);

    public int FourStar => Buckets.Sum(x => x.FourStar);

    public IReadOnlyList<GachaBucket> ForUid(long uid)
        => Buckets.Where(x => x.Uid == uid).OrderBy(x => x.GachaType).ToList();
}


/// <summary>
/// Builds <see cref="GachaSummary"/> values from the gacha tables.
/// </summary>
public static class GachaStatistics
{
    /// <summary>The table that holds this game's pulls.</summary>
    public static string TableFor(GameBiz biz) => biz.Game switch
    {
        "hk4e" => "GenshinGachaItem",
        "hkrpg" => "StarRailGachaItem",
        "nap" => "ZZZGachaItem",
        _ => throw new NotSupportedException($"没有 {biz.Value} 的抽卡表"),
    };

    public static GachaSummary Collect(GameBiz biz, IReadOnlyCollection<long>? uids = null)
        => Collect(TableFor(biz), uids);

    /// <param name="table">Table name, normally from <see cref="TableFor"/>.</param>
    /// <param name="uids">Accounts to include; empty means every account in the table.</param>
    public static GachaSummary Collect(string table, IReadOnlyCollection<long>? uids = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        var selected = uids is { Count: > 0 } ? uids.ToArray() : null;
        using var conn = StarwardDatabase.CreateConnection();
        string where = selected is null ? string.Empty : "WHERE Uid IN @uids";

        // RankType is stored as text by the importer ("5"), so the comparison goes through CAST rather than
        // relying on SQLite's implicit affinity.
        var rows = conn.Query<(long Uid, long GachaType, long Total, long FiveStar, long FourStar)>($"""
            SELECT Uid,
                   CAST(GachaType AS INTEGER) AS GachaType,
                   COUNT(*) AS Total,
                   SUM(CASE WHEN CAST(RankType AS INTEGER) >= 5 THEN 1 ELSE 0 END) AS FiveStar,
                   SUM(CASE WHEN CAST(RankType AS INTEGER) = 4 THEN 1 ELSE 0 END) AS FourStar
            FROM {table} {where}
            GROUP BY Uid, CAST(GachaType AS INTEGER)
            ORDER BY Uid, GachaType;
            """, new { uids = selected });

        var buckets = rows
            .Select(x => new GachaBucket(x.Uid, (int)x.GachaType, (int)x.Total, (int)x.FiveStar, (int)x.FourStar))
            .ToList();
        return new GachaSummary(buckets);
    }
}
