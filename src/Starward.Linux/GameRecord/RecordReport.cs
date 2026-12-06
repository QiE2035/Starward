using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Starward.Core.GameRecord.Genshin.SpiralAbyss;
using Starward.Core.GameRecord.StarRail.ForgottenHall;
using Starward.Core.GameRecord.ZZZ.ShiyuDefense;

namespace Starward.Linux.GameRecord;

/// <summary>One line of a record board: a label the page prints and the value next to it.</summary>
public sealed record RecordRow(string Label, string Value);


/// <summary>
/// A record board as the page shows it: a title, the period it covers, and a short list of figures.
/// </summary>
/// <remarks>
/// The Windows build draws these with Win2D charts. On Linux the same numbers are laid out as rows —
/// the boards are read for "how far did I get, how many stars, how many battles", which a list answers
/// as well as a chart, and it stays readable at any width.
/// </remarks>
public sealed record RecordBoard(string Title, string? Period, IReadOnlyList<RecordRow> Rows)
{
    /// <summary>True when the API says the player has no run in this period.</summary>
    public bool IsEmpty => Rows.Count == 0;
}


/// <summary>
/// Turns the record API's models into the rows the page prints. Everything here is a pure function of the
/// model, so the formatting can be checked without a cookie or a network.
/// </summary>
public static class RecordReport
{
    private const string NoData = "本期还没有记录";


    /// <summary>Genshin's Spiral Abyss: floors, stars, and the deepest chamber reached.</summary>
    public static RecordBoard ForSpiralAbyss(SpiralAbyssInfo? info)
    {
        if (info is null || !info.IsUnlock)
        {
            return new RecordBoard("深境螺旋", null, Array.Empty<RecordRow>());
        }

        var rows = new List<RecordRow>
        {
            new("总星数", $"{info.TotalStar}/{TotalStar(info)}"),
            new("最深抵达", string.IsNullOrWhiteSpace(info.MaxFloor) ? "—" : info.MaxFloor!),
            new("战斗次数", info.TotalBattleCount.ToString(CultureInfo.InvariantCulture)),
            new("获胜次数", info.TotalWinCount.ToString(CultureInfo.InvariantCulture)),
        };
        // The rank entries carry an avatar id rather than a name — the name would need the client's avatar
        // table — so only the figures are printed; a row of ids would be noise.
        if (info.FirstDamageRank is { Value: > 0 } damage)
        {
            rows.Add(new RecordRow("最强一击", damage.Value.ToString("N0", CultureInfo.InvariantCulture)));
        }
        if (info.FirstDefeatRank is { Value: > 0 } defeat)
        {
            rows.Add(new RecordRow("单间击败数", defeat.Value.ToString("N0", CultureInfo.InvariantCulture)));
        }

        foreach (SpiralAbyssFloor floor in info.Floors.Where(x => x.IsUnlock).OrderByDescending(x => x.Index))
        {
            rows.Add(new RecordRow($"第 {floor.Index} 层", $"{floor.Star}/{floor.MaxStar} 星"));
        }

        return new RecordBoard("深境螺旋", Period(info.StartTime, info.EndTime), rows);
    }


    /// <summary>Star Rail's Forgotten Hall (and the modes that reuse its shape).</summary>
    public static RecordBoard ForForgottenHall(ForgottenHallInfo? info, string title = "忘却之庭")
    {
        if (info is null || !info.HasData)
        {
            return new RecordBoard(title, null, Array.Empty<RecordRow>());
        }

        var rows = new List<RecordRow>
        {
            new("星数", info.ExtraStarNum > 0 ? $"{info.StarNum} (+{info.ExtraStarNum})" : info.StarNum.ToString(CultureInfo.InvariantCulture)),
            new("最高层", string.IsNullOrWhiteSpace(info.MaxFloor) ? "—" : info.MaxFloor),
            new("战斗次数", info.BattleNum.ToString(CultureInfo.InvariantCulture)),
        };
        if (!string.IsNullOrWhiteSpace(info.Name))
        {
            rows.Add(new("本期名称", info.Name!));
        }
        return new RecordBoard(title, Period(info.BeginTime, info.EndTime), rows);
    }


    /// <summary>ZZZ's Shiyu Defense: the deepest layer, the fastest clear, and the rating spread.</summary>
    public static RecordBoard ForShiyuDefense(ShiyuDefenseWrapper? wrapper)
    {
        ShiyuDefenseInfo? info = wrapper?.InfoV1;
        if (info is null || !info.HasData)
        {
            return new RecordBoard("式舆防卫战", null, Array.Empty<RecordRow>());
        }

        var rows = new List<RecordRow>
        {
            new("最深层数", info.MaxLayer.ToString(CultureInfo.InvariantCulture)),
            new("S 评价", info.RatingSTimes.ToString(CultureInfo.InvariantCulture)),
            new("A 评价", info.RatingATimes.ToString(CultureInfo.InvariantCulture)),
        };
        if (info.FastLayerTime > 0)
        {
            rows.Add(new RecordRow("最快通关", $"{info.FastLayerTime} 秒"));
        }
        rows.Add(new RecordRow("楼层", $"{info.AllFloorDetail?.Count ?? 0} 层有记录"));
        return new RecordBoard("式舆防卫战", Period(info.BeginTime, info.EndTime), rows);
    }


    private static int TotalStar(SpiralAbyssInfo info) =>
        info.Floors?.Where(x => x.IsUnlock).Sum(x => x.MaxStar) ?? 0;


    private static string? Period(DateTimeOffset begin, DateTimeOffset end) =>
        end == default ? null : $"{begin.LocalDateTime:yyyy-MM-dd} — {end.LocalDateTime:yyyy-MM-dd}";


    /// <summary>The text a board shows when there is nothing this period, so the page never prints a blank card.</summary>
    public static RecordBoard Empty(string title, string note = NoData) =>
        new(title, null, new[] { new RecordRow("状态", note) });
}
