using System;
using System.Collections.Generic;
using System.IO;
using Dapper;
using SkiaSharp;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

[Collection("database")]
public class GachaTrendTests
{
    private static readonly GameBiz Genshin = new(GameBiz.hk4e_cn);


    private static void NewDatabase()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        StarwardDatabase.SetDatabase(folder);
    }


    private static void Insert(long uid, long id, int gachaType, string time)
    {
        using var conn = StarwardDatabase.CreateConnection();
        conn.Execute("""
            INSERT INTO GenshinGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
            VALUES (@uid, @id, @name, @time, 1, '角色', '3', @gachaType, 1, 'zh-cn');
            """, new { uid, id, name = $"item {id}", time, gachaType = gachaType.ToString() });
    }


    [Fact]
    public void Buckets_pulls_by_day_and_pool()
    {
        NewDatabase();
        var today = new DateOnly(2026, 12, 7);
        Insert(1, 1, 301, "2026-12-07 10:00:00");
        Insert(1, 2, 301, "2026-12-07 11:00:00");
        Insert(1, 3, 301, "2026-12-05 09:00:00");
        Insert(1, 4, 200, "2026-12-06 09:00:00");

        GachaTrend trend = GachaTrendBuilder.Collect(Genshin, 1, days: 5, today: today);

        Assert.Equal(new DateOnly(2026, 12, 3), trend.FirstDay);
        Assert.Equal(5, trend.Days);
        GachaTrendSeries featured = trend.Series.Single(x => x.GachaType == 301);
        Assert.Equal(3, featured.Total);
        // 12-03, 12-04, 12-05, 12-06, 12-07
        Assert.Equal(new[] { 0, 0, 1, 0, 2 }, featured.Days);
        GachaTrendSeries standard = trend.Series.Single(x => x.GachaType == 200);
        Assert.Equal(new[] { 0, 0, 0, 1, 0 }, standard.Days);
    }


    [Fact]
    public void Rows_outside_the_window_or_from_another_account_are_ignored()
    {
        NewDatabase();
        var today = new DateOnly(2026, 12, 7);
        Insert(1, 1, 301, "2026-11-01 10:00:00");
        Insert(1, 2, 301, "2026-12-07 10:00:00");
        Insert(2, 3, 301, "2026-12-07 10:00:00");

        GachaTrend trend = GachaTrendBuilder.Collect(Genshin, 1, days: 3, today: today);

        Assert.Equal(1, trend.Total);
        Assert.Single(trend.Series);
    }


    [Fact]
    public void An_account_without_history_has_no_series()
    {
        NewDatabase();
        GachaTrend trend = GachaTrendBuilder.Collect(Genshin, 42);

        Assert.Empty(trend.Series);
        Assert.Equal(0, trend.Total);
        Assert.Equal(GachaTrendBuilder.DefaultDays, trend.Days);
    }


    [Fact]
    public void The_window_is_capped_at_a_year()
    {
        NewDatabase();
        GachaTrend trend = GachaTrendBuilder.Collect(Genshin, 1, days: 5000, today: new DateOnly(2026, 12, 7));

        Assert.Equal(GachaTrendBuilder.MaxDays, trend.Days);
        Assert.Equal(new DateOnly(2026, 12, 7).AddDays(-(GachaTrendBuilder.MaxDays - 1)), trend.FirstDay);
        Assert.Equal(0, trend.Total);
    }


    [Fact]
    public void The_chart_draws_lines_for_a_non_empty_trend_and_says_so_when_empty()
    {
        NewDatabase();
        var today = new DateOnly(2026, 12, 7);
        Insert(1, 1, 301, "2026-12-07 10:00:00");
        Insert(1, 2, 301, "2026-12-04 10:00:00");

        GachaTrend trend = GachaTrendBuilder.Collect(Genshin, 1, days: 7, today: today);
        using SKBitmap drawn = GachaTrendRenderer.Render(trend, 1, Genshin);
        Assert.True(ContainsColour(drawn, new SKColor(92, 140, 214)), "the featured pool line should be drawn");

        GachaTrend empty = GachaTrendBuilder.Collect(Genshin, 999, days: 7, today: today);
        using SKBitmap blank = GachaTrendRenderer.Render(empty, 999, Genshin);
        Assert.False(ContainsColour(blank, new SKColor(92, 140, 214)), "an empty trend must not draw a line");

        if (Environment.GetEnvironmentVariable("STARWARD_CHART_PREVIEW") == "1")
        {
            string path = Path.Combine(PathHierarchy(), "gacha-trend.png");
            using var image = SKImage.FromBitmap(drawn);
            using var data = image.Encode(SKEncodedImageFormat.Png, 92);
            using var stream = File.Create(path);
            data.SaveTo(stream);
        }
    }


    private static string PathHierarchy()
    {
        // Walk up from the test binary until the repository root shows itself.
        string folder = AppContext.BaseDirectory;
        while (folder is { Length: > 1 } && !File.Exists(Path.Combine(folder, "Starward.slnx")))
        {
            folder = Path.GetDirectoryName(folder.TrimEnd(Path.DirectorySeparatorChar)) ?? "/";
        }
        string docs = Path.Combine(folder, "docs", "linux-port");
        return Directory.Exists(docs) ? docs : Path.GetTempPath();
    }


    private static bool ContainsColour(SKBitmap bitmap, SKColor wanted)
    {
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            for (int x = 0; x < bitmap.Width; x += 2)
            {
                SKColor pixel = bitmap.GetPixel(x, y);
                if (Math.Abs(pixel.Red - wanted.Red) <= 8
                    && Math.Abs(pixel.Green - wanted.Green) <= 8
                    && Math.Abs(pixel.Blue - wanted.Blue) <= 8)
                {
                    return true;
                }
            }
        }
        return false;
    }
}
