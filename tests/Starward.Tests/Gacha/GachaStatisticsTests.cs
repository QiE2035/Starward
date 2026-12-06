using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

[Collection("database")]
public sealed class GachaStatisticsTests : IDisposable
{
    private readonly string _folder;

    public GachaStatisticsTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sw-gacha-stats-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(_folder);
        StarwardDatabase.SetDatabase(_folder);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
            // A pooled connection still holds the file; the temp folder is disposable anyway.
        }
    }

    private static GameBiz Genshin => new(GameBiz.hk4e_cn);

    [Fact]
    public void Counts_pulls_per_pool_and_ranks()
    {
        UigfImporter.ImportFromJson(Json(1000,
            (100, 3), (100, 3), (100, 5), (200, 3), (301, 4), (301, 5), (301, 5)));

        var summary = GachaStatistics.Collect(Genshin);

        Assert.Equal(7, summary.Total);
        Assert.Equal(3, summary.FiveStar);
        Assert.Equal(1, summary.FourStar);

        var pools = summary.ForUid(1000);
        Assert.Equal(3, pools.Count);
        Assert.Equal((100, 3, 1), (pools[0].GachaType, pools[0].Total, pools[0].FiveStar));
        Assert.Equal((200, 1, 0), (pools[1].GachaType, pools[1].Total, pools[1].FiveStar));
        Assert.Equal((301, 3, 2), (pools[2].GachaType, pools[2].Total, pools[2].FiveStar));
    }


    [Fact]
    public void Average_appears_only_once_a_pool_has_a_five_star()
    {
        UigfImporter.ImportFromJson(Json(1000, (301, 3), (301, 3), (301, 3), (301, 5)));

        var pool = GachaStatistics.Collect(Genshin).ForUid(1000).Single();

        Assert.Equal(4, pool.Total);
        Assert.Equal(4d, pool.PullsPerFiveStar);

        UigfImporter.ImportFromJson(Json(2000, (301, 3), (301, 4)));

        var noFiveStar = GachaStatistics.Collect(Genshin).ForUid(2000).Single();
        Assert.Null(noFiveStar.PullsPerFiveStar);
    }


    [Fact]
    public void Accounts_stay_apart()
    {
        UigfImporter.ImportFromJson(Json(1000, (301, 3), (301, 3)));
        UigfImporter.ImportFromJson(Json(2000, (301, 5)));

        var summary = GachaStatistics.Collect(Genshin, [2000]);

        Assert.Equal([2000L], summary.Uids);
        Assert.Equal(1, summary.Total);
        Assert.Empty(summary.ForUid(1000));
    }


    [Fact]
    public void Chart_is_drawn_for_an_account_and_stays_blank_for_another()
    {
        UigfImporter.ImportFromJson(Json(1000, (100, 3), (301, 5), (301, 5), (301, 3), (302, 4)));

        var summary = GachaStatistics.Collect(Genshin);

        using var chart = GachaChartRenderer.Render(summary, 1000, Genshin, 640);
        using var missing = GachaChartRenderer.Render(summary, 2000, Genshin, 640);

        Assert.True(chart.Height > missing.Height, $"有卡池的图应更高：{chart.Height} vs {missing.Height}");
        Assert.Equal(640, chart.Width);

        // The bar paint is distinctive enough to prove something was drawn into the bar area.
        var bar = new SKColor(92, 140, 214);
        Assert.True(ContainsColour(chart, bar), "条形颜色没有出现");
        Assert.False(ContainsColour(missing, bar), "空账号不应该画出条形");
    }


    [Fact]
    public void Preview_is_written_when_a_path_is_given()
    {
        string? preview = Environment.GetEnvironmentVariable("STARWARD_CHART_PREVIEW");
        if (string.IsNullOrEmpty(preview))
        {
            return;
        }

        UigfImporter.ImportFromJson(Json(501051152,
            (100, 3), (200, 3), (200, 3), (301, 3), (301, 5), (301, 4), (301, 3), (301, 3), (302, 5), (400, 3)));

        var summary = GachaStatistics.Collect(Genshin);
        using var bitmap = GachaChartRenderer.Render(summary, 501051152, Genshin, 720);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(preview);
        data.SaveTo(stream);
    }


    [Fact]
    public void Pool_names_cover_the_known_ids_and_fall_back()
    {
        Assert.Equal("角色活动祈愿", GachaPoolName.For(Genshin, 301));
        Assert.Equal("光锥活动跃迁", GachaPoolName.For("hkrpg", 12));
        Assert.Equal("邦布频段", GachaPoolName.For("nap", 5));
        Assert.Equal("999 号卡池", GachaPoolName.For("hk4e", 999));
    }


    [Fact]
    public void Unknown_game_has_no_table()
    {
        Assert.Throws<NotSupportedException>(() => GachaStatistics.TableFor(new GameBiz(GameBiz.hyg_cn)));
    }


    private static bool ContainsColour(SKBitmap bitmap, SKColor colour)
    {
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            for (int x = 0; x < bitmap.Width; x += 2)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Red == colour.Red && pixel.Green == colour.Green && pixel.Blue == colour.Blue)
                {
                    return true;
                }
            }
        }

        return false;
    }


    /// <summary>One UIGF file with a single Genshin account; each entry is (gacha_type, rank_type).</summary>
    private static string Json(long uid, params (int GachaType, int RankType)[] items)
    {
        var list = new List<string>();
        int id = 1;
        foreach (var (gachaType, rankType) in items)
        {
            list.Add($$"""
                {"uid":"{{uid}}","id":"{{id++}}","gacha_type":"{{gachaType}}","name":"物品{{id}}","item_type":"角色","rank_type":"{{rankType}}","time":"2026-01-0{{(id % 9) + 1}} 12:00:00","item_id":"1000{{id}}","count":"1","lang":"zh-cn"}
                """);
        }

        return $$"""
            {"info":{"export_time":"2026-01-01 00:00:00","export_app":"test","export_app_version":"1","version":"v4.2"},
             "hk4e":[{"uid":"{{uid}}","timezone":8,"lang":"zh-cn","list":[{{string.Join(",", list)}}]}]}
            """;
    }
}
