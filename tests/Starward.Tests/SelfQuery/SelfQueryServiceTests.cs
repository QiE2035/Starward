using Xunit;
using Starward.Core.SelfQuery;
using Starward.Linux.Data;
using Starward.Linux.SelfQuery;

namespace Starward.Tests.SelfQuery;

/// <summary>
/// The local half of the self-help query: what lands in the database and how the numbers are answered.
/// </summary>
/// <remarks>
/// The HTTP sweep is upstream code (<see cref="SelfQueryClient"/>), and its paging loop is only reachable
/// with a live endpoint, so what is covered here is everything this port owns: idempotent storage,
/// month-scoped replacement on "update all", and the add/subtract totals the page shows.
/// </remarks>

[Collection("database")]
public class SelfQueryServiceTests : IDisposable
{
    private readonly string _folder;

    public SelfQueryServiceTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "starward-selfquery-" + Guid.NewGuid().ToString("N"));
        StarwardDatabase.SetDatabase(Directory.CreateDirectory(_folder).FullName);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }

    private static GenshinQueryItem Genshin(long uid, long id, long add, DateTime time, GenshinQueryType type = GenshinQueryType.Primogem)
        => new()
        {
            Uid = uid,
            Id = id,
            AddNum = add,
            Reason = "test",
            DateTime = time,
            Type = type,
            Icon = "icon",
            Level = 1,
            Quality = 5,
            Name = "name",
        };

    [Fact]
    public void InsertGenshinQueryItems_SumsAddsAndSubtractsSeparately()
    {
        var service = new SelfQueryService();
        service.InsertGenshinQueryItems(1, GenshinQueryType.Primogem, new List<GenshinQueryItem>
        {
            Genshin(1, 100, 60, new DateTime(2026, 3, 1, 8, 0, 0)),
            Genshin(1, 101, 40, new DateTime(2026, 3, 2, 8, 0, 0)),
            Genshin(1, 102, -30, new DateTime(2026, 3, 3, 8, 0, 0)),
        });

        var (add, sub) = service.GetGenshinQueryItemsNumSum(1, GenshinQueryType.Primogem);

        Assert.Equal(100L, add);
        Assert.Equal(-30L, sub);
    }

    [Fact]
    public void InsertGenshinQueryItems_IsIdempotentForTheSameRecord()
    {
        var service = new SelfQueryService();
        var item = Genshin(1, 100, 60, new DateTime(2026, 3, 1, 8, 0, 0));

        service.InsertGenshinQueryItems(1, GenshinQueryType.Primogem, new List<GenshinQueryItem> { item });
        service.InsertGenshinQueryItems(1, GenshinQueryType.Primogem, new List<GenshinQueryItem> { item });

        var (add, _) = service.GetGenshinQueryItemsNumSum(1, GenshinQueryType.Primogem);
        Assert.True(add == 60L, $"the same record fetched twice must not double the total, got {add}");
        Assert.Single(service.GetGenshinUids());
    }

    [Fact]
    public void InsertGenshinQueryItems_WithAll_ReplacesTheWholeMonth()
    {
        var service = new SelfQueryService();
        service.InsertGenshinQueryItems(1, GenshinQueryType.Primogem, new List<GenshinQueryItem>
        {
            Genshin(1, 100, 60, new DateTime(2026, 3, 1, 8, 0, 0)),
            Genshin(1, 101, 40, new DateTime(2026, 3, 2, 8, 0, 0)),
            Genshin(1, 200, 10, new DateTime(2026, 4, 1, 8, 0, 0)),
        });

        // A record the server withdrew, plus a corrected amount: the month is rewritten from scratch.
        service.InsertGenshinQueryItems(1, GenshinQueryType.Primogem, new List<GenshinQueryItem>
        {
            Genshin(1, 100, 999, new DateTime(2026, 3, 1, 8, 0, 0)),
        }, all: true);

        var (add, _) = service.GetGenshinQueryItemsNumSum(1, GenshinQueryType.Primogem);
        Assert.True(add == 1009L, $"March keeps only the corrected record and April is untouched, got {add}");
    }

    [Fact]
    public void GetZZZQueryItemsNumSum_CountsGiftRecordsInsteadOfSumming()
    {
        var service = new SelfQueryService();
        var items = new List<ZZZQueryItem>
        {
            new() { Uid = 7, Id = 1, Type = ZZZQueryType.PurchaseGift, AddNum = 0, Reason = "gift", DateTime = new DateTime(2026, 5, 1) },
            new() { Uid = 7, Id = 2, Type = ZZZQueryType.PurchaseGift, AddNum = 0, Reason = "gift", DateTime = new DateTime(2026, 5, 2) },
        };
        service.InsertZZZQueryItems(7, ZZZQueryType.PurchaseGift, items);

        var (add, sub) = service.GetZZZQueryItemsNumSum(7, ZZZQueryType.PurchaseGift);

        // Gift rows carry no amount, so the record count is what the page shows.
        Assert.True(add == 2L, $"expected 2 gift records, got {add}");
        Assert.Equal(0L, sub);
    }

    [Fact]
    public void GetZZZQueryItemsNumSum_SumsSignedAmountsForTheOtherTypes()
    {
        var service = new SelfQueryService();
        service.InsertZZZQueryItems(7, ZZZQueryType.Battery, new List<ZZZQueryItem>
        {
            new() { Uid = 7, Id = 1, Type = ZZZQueryType.Battery, AddNum = 40, Reason = "a", DateTime = new DateTime(2026, 5, 1) },
            new() { Uid = 7, Id = 2, Type = ZZZQueryType.Battery, AddNum = -15, Reason = "b", DateTime = new DateTime(2026, 5, 2) },
        });

        var (add, sub) = service.GetZZZQueryItemsNumSum(7, ZZZQueryType.Battery);

        Assert.Equal(40L, add);
        Assert.Equal(-15L, sub);
    }

    [Fact]
    public void GetStarRailQueryItemsNumSum_KeepsGamesApart()
    {
        var service = new SelfQueryService();
        service.InsertStarRailQueryItems(9, StarRailQueryType.Dreams, new List<StarRailQueryItem>
        {
            new() { Id = 1, Uid = 9, Type = StarRailQueryType.Dreams, Action = "a", AddNum = 300, Time = new DateTime(2026, 6, 1) },
        });

        Assert.Equal((300L, 0L), service.GetStarRailQueryItemsNumSum(9, StarRailQueryType.Dreams));
        Assert.Equal((0L, 0L), service.GetStarRailQueryItemsNumSum(9, StarRailQueryType.Stellar));
        Assert.Equal((0L, 0L), service.GetGenshinQueryItemsNumSum(9, GenshinQueryType.Primogem));
    }
}
