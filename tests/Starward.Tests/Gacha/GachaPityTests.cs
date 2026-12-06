using System;
using System.IO;
using System.Threading.Tasks;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

/// <summary>
/// The pity counter is arithmetic over rows, so every case writes its own fixture rows into a fresh database
/// and reads the history back. No network, no game.
/// </summary>
[Collection("database")]
public class GachaPityTests : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "sw-pity-" + Guid.NewGuid().ToString("N"))).FullName;

    public GachaPityTests()
    {
        StarwardDatabase.Reset();
        StarwardDatabase.SetDatabase(_folder);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }


    private static void Insert(long uid, long id, int gachaType, int rank, string name, string time)
    {
        using var conn = StarwardDatabase.CreateConnection();
        conn.Execute("""
            INSERT INTO GenshinGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
            VALUES (@uid, @id, @name, @time, @id, '角色', @rank, @gachaType, 1, 'zh-cn');
            """, new { uid, id, name, time, rank = rank.ToString(), gachaType = gachaType.ToString() });
    }


    [Fact]
    public void Each_five_star_is_labelled_with_the_pulls_it_took()
    {
        Insert(1, 1, 301, 3, "三星", "2026-11-01 10:00:00");
        Insert(1, 2, 301, 5, "五星甲", "2026-11-01 10:01:00");
        Insert(1, 3, 301, 4, "四星", "2026-11-01 10:02:00");
        Insert(1, 4, 301, 3, "三星", "2026-11-01 10:03:00");
        Insert(1, 5, 301, 5, "五星乙", "2026-11-01 10:04:00");

        var history = Assert.Single(GachaPity.Collect(new GameBiz(GameBiz.hk4e_cn), 1));

        Assert.Equal(2, history.Entries.Count);
        Assert.Equal("五星甲", history.Entries[0].Name);
        Assert.Equal(2, history.Entries[0].Pulls);
        Assert.Equal("五星乙", history.Entries[1].Name);
        Assert.Equal(3, history.Entries[1].Pulls);
        Assert.Equal(2.5, history.AveragePulls);
        Assert.Equal(0, history.CurrentPity);
    }


    [Fact]
    public void Pulls_after_the_last_five_star_are_the_current_pity()
    {
        Insert(2, 1, 301, 5, "五星", "2026-11-01 10:00:00");
        Insert(2, 2, 301, 3, "三星", "2026-11-01 10:01:00");
        Insert(2, 3, 301, 3, "三星", "2026-11-01 10:02:00");

        var history = Assert.Single(GachaPity.Collect(new GameBiz(GameBiz.hk4e_cn), 2));

        Assert.Equal(1, history.Entries[0].Pulls);
        Assert.Equal(2, history.CurrentPity);
    }


    [Fact]
    public void Pools_are_counted_separately_because_pity_is_per_pool()
    {
        Insert(3, 1, 301, 5, "常驻五星", "2026-11-01 10:00:00");
        Insert(3, 2, 200, 3, "三星", "2026-11-01 10:01:00");
        Insert(3, 3, 200, 5, "限定五星", "2026-11-01 10:02:00");

        var histories = GachaPity.Collect(new GameBiz(GameBiz.hk4e_cn), 3);

        Assert.Equal(2, histories.Count);
        Assert.Equal(200, histories[0].GachaType);
        Assert.Equal(2, histories[0].Entries[0].Pulls);
        Assert.Equal(301, histories[1].GachaType);
        Assert.Equal(1, histories[1].Entries[0].Pulls);
    }


    [Fact]
    public void Accounts_do_not_share_a_counter()
    {
        Insert(4, 1, 301, 3, "三星", "2026-11-01 10:00:00");
        Insert(5, 2, 301, 5, "别人的五星", "2026-11-01 10:00:00");

        var history = Assert.Single(GachaPity.Collect(new GameBiz(GameBiz.hk4e_cn), 4));

        Assert.Empty(history.Entries);
        Assert.Equal(1, history.CurrentPity);
        Assert.Null(history.AveragePulls);
    }


    [Fact]
    public void An_empty_table_yields_no_histories()
    {
        Assert.Empty(GachaPity.Collect(new GameBiz(GameBiz.hk4e_cn), 9));
    }
}
