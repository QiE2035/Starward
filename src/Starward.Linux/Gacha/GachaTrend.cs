using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;

namespace Starward.Linux.Gacha;

/// <summary>Pulls per day for one pool.</summary>
/// <param name="GachaType">The pool id as the game writes it.</param>
/// <param name="Days">One count per day, oldest first; days without pulls are 0.</param>
public sealed record GachaTrendSeries(int GachaType, IReadOnlyList<int> Days)
{
    public int Total => Days.Sum();

    public int Peak => Days.Count == 0 ? 0 : Days.Max();
}


/// <summary>Where a trend starts and how many days it covers.</summary>
/// <param name="FirstDay">Oldest day in the window.</param>
/// <param name="Days">Window length, which is known even when no pool has a series.</param>
/// <param name="Series">Pools that have at least one pull in the window.</param>
public sealed record GachaTrend(DateOnly FirstDay, int Days, IReadOnlyList<GachaTrendSeries> Series)
{
    public int Total => Series.Sum(x => x.Total);

    public DateOnly DayAt(int index) => FirstDay.AddDays(index);
}


/// <summary>
/// Builds a per-day pull series out of the gacha tables.
/// </summary>
/// <remarks>
/// <c>Time</c> is stored as <c>yyyy-MM-dd HH:mm:ss</c> text, which sorts and truncates as text, so the day is
/// <c>substr(Time, 1, 10)</c>. The window always ends today (local time) and never spans more than a year.
/// </remarks>
public static class GachaTrendBuilder
{
    public const int DefaultDays = 30;

    public const int MaxDays = 366;


    /// <summary>Collects the last <paramref name="days"/> days for one account.</summary>
    public static GachaTrend Collect(GameBiz biz, long uid, int days = DefaultDays, DateOnly? today = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        if (days > MaxDays)
        {
            days = MaxDays;
        }

        string table = GachaStatistics.TableFor(biz);
        DateOnly end = today ?? DateOnly.FromDateTime(DateTime.Now);
        DateOnly start = end.AddDays(-(days - 1));

        using var conn = StarwardDatabase.CreateConnection();
        var rows = conn.Query<DayRow>($"""
            SELECT CAST(GachaType AS INTEGER) AS GachaType, substr(Time, 1, 10) AS Day, COUNT(*) AS Pulls
            FROM {table}
            WHERE Uid = @uid AND substr(Time, 1, 10) >= @start
            GROUP BY CAST(GachaType AS INTEGER), Day
            ORDER BY GachaType, Day;
            """, new { uid, start = start.ToString("yyyy-MM-dd") }).AsList();

        var byPool = new Dictionary<int, int[]>();
        foreach (var row in rows)
        {
            if (!DateOnly.TryParse(row.Day, out DateOnly day))
            {
                continue;
            }
            int index = day.DayNumber - start.DayNumber;
            if (index < 0 || index >= days)
            {
                continue;
            }
            if (!byPool.TryGetValue(row.GachaType, out int[]? counters))
            {
                counters = new int[days];
                byPool[row.GachaType] = counters;
            }
            counters[index] += (int)row.Pulls;
        }

        var series = byPool
            .OrderBy(x => x.Key)
            .Select(x => new GachaTrendSeries(x.Key, x.Value))
            .ToArray();
        return new GachaTrend(start, days, series);
    }


    private sealed class DayRow
    {
        public int GachaType { get; set; }

        public string Day { get; set; } = string.Empty;

        public long Pulls { get; set; }
    }
}
