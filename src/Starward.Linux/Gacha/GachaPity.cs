using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;

namespace Starward.Linux.Gacha;

/// <summary>One five-star and how many pulls of that pool it took.</summary>
/// <param name="Name">Item name as the log reports it.</param>
/// <param name="Time">When it dropped.</param>
/// <param name="Pulls">Pulls in this pool since the previous five-star (inclusive of this one).</param>
public sealed record GachaPityEntry(string Name, DateTime Time, int Pulls);


/// <summary>A pool's five-star history for one account.</summary>
/// <param name="Uid">Account the pulls belong to.</param>
/// <param name="GachaType">Pool id as the game reports it.</param>
/// <param name="Entries">Five-stars in pull order, oldest first.</param>
public sealed record GachaPityHistory(long Uid, int GachaType, IReadOnlyList<GachaPityEntry> Entries)
{
    /// <summary>Pulls per five-star across the history, or null while the pool has none.</summary>
    public double? AveragePulls => Entries.Count > 0 ? (double)Entries.Sum(x => x.Pulls) / Entries.Count : null;

    /// <summary>Pulls since the newest five-star, i.e. where the pity counter stands now.</summary>
    public int CurrentPity { get; init; }
}


/// <summary>
/// Reads a pool's five-star history out of the gacha tables and labels each drop with the pulls it took.
/// </summary>
/// <remarks>
/// The tables only hold what the log gave us, so the first five-star of a pool is counted from the first pull
/// the database knows about — the real counter may have carried over from pulls that were never fetched. The
/// entry order is (Time, Id) because the log's id increases with the pull order, and both are needed when two
/// pulls share a timestamp.
/// </remarks>
public static class GachaPity
{
    /// <summary>Rows are read in pull order; the pity counter is per pool, so pools are read separately.</summary>
    public static IReadOnlyList<GachaPityHistory> Collect(GameBiz biz, long uid)
    {
        string table = GachaStatistics.TableFor(biz);
        using var conn = StarwardDatabase.CreateConnection();

        var rows = conn.Query<Row>($"""
            SELECT CAST(Id AS INTEGER) AS Id,
                   CAST(GachaType AS INTEGER) AS GachaType,
                   CAST(RankType AS INTEGER) AS Rank,
                   Name,
                   Time
            FROM {table}
            WHERE Uid = @uid
            ORDER BY CAST(GachaType AS INTEGER), Time, CAST(Id AS INTEGER);
            """, new { uid });

        var histories = new List<GachaPityHistory>();
        foreach (var pool in rows.GroupBy(x => x.GachaType).OrderBy(x => x.Key))
        {
            var entries = new List<GachaPityEntry>();
            int sinceLast = 0;
            foreach (Row row in pool)
            {
                sinceLast++;
                if (row.Rank < 5)
                {
                    // A 4-star does not change the five-star counter, and the 50/50 flag only flips on a
                    // five-star, so there is nothing to record here.
                    continue;
                }

                entries.Add(new GachaPityEntry(row.Name, row.Time, sinceLast));
                sinceLast = 0;
            }

            histories.Add(new GachaPityHistory(uid, pool.Key, entries) { CurrentPity = sinceLast });
        }

        return histories;
    }


    private sealed class Row
    {
        public long Id { get; set; }

        public int GachaType { get; set; }

        public int Rank { get; set; }

        public string Name { get; set; } = "";

        public DateTime Time { get; set; }
    }
}
