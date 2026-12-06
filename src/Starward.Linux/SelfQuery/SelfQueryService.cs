using Dapper;
using Starward.Core;
using Starward.Core.SelfQuery;
using Starward.Linux.Data;

namespace Starward.Linux.SelfQuery;

/// <summary>
/// Pulls the official self-help query records (top-up, primo, item history) into the local database.
/// </summary>
/// <remarks>
/// <para>
/// The HTTP half is upstream code: <see cref="SelfQueryClient"/> signs, retries and parses the
/// endpoints, so this class only owns the local half — paging until a page comes back short, storing
/// what is new, and answering "how much was added / taken away for this uid". Same shape as
/// <c>Starward/Features/SelfQuery/SelfQueryService.cs</c>; the Windows version asks the user to paste a
/// URL from the web page, which is unchanged here.
/// </para>
/// <para>
/// <c>INSERT OR REPLACE</c> keeps the sweep idempotent: the same record fetched twice lands once, and
/// "update all" first deletes the months it is about to rewrite so a corrected record replaces the old
/// one instead of doubling the totals.
/// </para>
/// </remarks>
public sealed class SelfQueryService
{
    private const int PageSize = 20;

    private readonly SelfQueryClient _client;

    public SelfQueryService(SelfQueryClient? client = null) => _client = client ?? new SelfQueryClient();

    public SelfQueryUserInfo? UserInfo => _client.UserInfo;

    public async Task<SelfQueryUserInfo> InitializeAsync(string url, GameBiz gameBiz, CancellationToken cancellationToken = default)
        => await _client.InitializeAsync(url, gameBiz, cancellationToken).ConfigureAwait(false);

    public void EnsureInitialized() => _client.EnsureInitialized();

    public void Reset() => _client.Reset();

    #region Genshin

    public List<long> GetGenshinUids()
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.Query<long>("SELECT DISTINCT Uid FROM GenshinQueryItem;").ToList();
    }

    public (long Add, long Sub) GetGenshinQueryItemsNumSum(long uid, GenshinQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        long add = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;",
            new { uid, type });
        long sub = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;",
            new { uid, type });
        return (add, sub);
    }

    private long GetGenshinLastId(long uid, GenshinQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.QueryFirstOrDefault<long>(
            "SELECT Id FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;",
            new { uid, type });
    }

    internal int InsertGenshinQueryItems(long uid, GenshinQueryType type, List<GenshinQueryItem> items, bool all = false)
    {
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();
        if (all)
        {
            foreach (var month in Months(items.Select(x => x.DateTime)))
            {
                con.Execute(
                    "DELETE FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND DateTime LIKE @time;",
                    new { uid, type, time = month + "%" }, transaction);
            }
        }

        con.Execute("""
            INSERT OR REPLACE INTO GenshinQueryItem (Uid, Id, AddNum, Reason, DateTime, Type, Icon, Level, Quality, Name)
            VALUES (@Uid, @Id, @AddNum, @Reason, @DateTime, @Type, @Icon, @Level, @Quality, @Name);
            """, items, transaction);
        transaction.Commit();
        return Count(con, "GenshinQueryItem", uid, type);
    }

    public async Task<(long Add, long Sub)> UpdateGenshinQueryItemsAsync(
        GenshinQueryType type, IProgress<int>? progress = null, bool all = false, CancellationToken cancellationToken = default)
    {
        _client.EnsureInitialized();
        long uid = _client.UserInfo?.Uid ?? 0;
        long lastId = GetGenshinLastId(uid, type);
        long endId = 0;
        var items = new List<GenshinQueryItem>(PageSize);

        for (int page = 1; ; page++)
        {
            progress?.Report(page);
            var pageItems = await _client.GetGenshinQueryItemsAsync(type, endId, cancellationToken).ConfigureAwait(false);
            items.AddRange(pageItems);
            if (pageItems.Count < PageSize)
            {
                break;
            }

            endId = pageItems[^1].Id;
            if (!all && endId <= lastId)
            {
                break;
            }
        }

        InsertGenshinQueryItems(uid, type, items, all);
        return GetGenshinQueryItemsNumSum(uid, type);
    }

    #endregion

    #region Star Rail

    public List<long> GetStarRailUids()
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.Query<long>("SELECT DISTINCT Uid FROM StarRailQueryItem;").ToList();
    }

    public (long Add, long Sub) GetStarRailQueryItemsNumSum(long uid, StarRailQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        long add = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;",
            new { uid, type });
        long sub = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;",
            new { uid, type });
        return (add, sub);
    }

    private long GetStarRailLastId(long uid, StarRailQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.QueryFirstOrDefault<long>(
            "SELECT Id FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;",
            new { uid, type });
    }

    internal int InsertStarRailQueryItems(long uid, StarRailQueryType type, List<StarRailQueryItem> items, bool all = false)
    {
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();
        if (all)
        {
            foreach (var month in Months(items.Select(x => x.Time)))
            {
                con.Execute(
                    "DELETE FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND Time LIKE @time;",
                    new { uid, type, time = month + "%" }, transaction);
            }
        }

        con.Execute("""
            INSERT OR REPLACE INTO StarRailQueryItem
                (Id, Uid, Type, Action, AddNum, Time, RelicName, RelicLevel, RelicRarity, EquipmentName, EquipmentLevel, EquipmentRarity)
            VALUES
                (@Id, @Uid, @Type, @Action, @AddNum, @Time, @RelicName, @RelicLevel, @RelicRarity, @EquipmentName, @EquipmentLevel, @EquipmentRarity);
            """, items, transaction);
        transaction.Commit();
        return Count(con, "StarRailQueryItem", uid, type);
    }

    public async Task<(long Add, long Sub)> UpdateStarRailQueryItemsAsync(
        StarRailQueryType type, IProgress<int>? progress = null, bool all = false, CancellationToken cancellationToken = default)
    {
        _client.EnsureInitialized();
        long uid = _client.UserInfo?.Uid ?? 0;
        long lastId = GetStarRailLastId(uid, type);
        long endId = 0;
        var items = new List<StarRailQueryItem>(PageSize);

        for (int page = 1; ; page++)
        {
            progress?.Report(page);
            var pageItems = await _client.GetStarRailQueryItemsAsync(type, endId, PageSize, null, null, cancellationToken).ConfigureAwait(false);
            items.AddRange(pageItems);
            if (pageItems.Count < PageSize)
            {
                break;
            }

            endId = pageItems[^1].Id;
            if (!all && endId <= lastId)
            {
                break;
            }
        }

        InsertStarRailQueryItems(uid, type, items, all);
        return GetStarRailQueryItemsNumSum(uid, type);
    }

    #endregion

    #region Zenless Zone Zero

    public List<long> GetZZZUids()
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.Query<long>("SELECT DISTINCT Uid FROM ZZZQueryItem;").ToList();
    }

    public (long Add, long Sub) GetZZZQueryItemsNumSum(long uid, ZZZQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        if (type is ZZZQueryType.PurchaseGift)
        {
            // Gift records carry no signed amount; the count is the number reported.
            return (con.QueryFirstOrDefault<long>(
                "SELECT COUNT(*) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type;", new { uid, type }), 0);
        }

        long add = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;",
            new { uid, type });
        long sub = con.QueryFirstOrDefault<long>(
            "SELECT IFNULL(SUM(AddNum), 0) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;",
            new { uid, type });
        return (add, sub);
    }

    private long GetZZZLastId(long uid, ZZZQueryType type)
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.QueryFirstOrDefault<long>(
            "SELECT Id FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;",
            new { uid, type });
    }

    internal int InsertZZZQueryItems(long uid, ZZZQueryType type, List<ZZZQueryItem> items, bool all = false)
    {
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();
        if (all)
        {
            foreach (var month in Months(items.Select(x => x.DateTime)))
            {
                con.Execute(
                    "DELETE FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND DateTime LIKE @time;",
                    new { uid, type, time = month + "%" }, transaction);
            }
        }

        con.Execute("""
            INSERT OR REPLACE INTO ZZZQueryItem
                (Id, Uid, Type, Reason, AddNum, DateTime, EquipName, EquipRarity, EquipLevel, WeaponName, WeaponRarity, WeaponLevel, ClientIp, ActionName, CardType, ItemName)
            VALUES
                (@Id, @Uid, @Type, @Reason, @AddNum, @DateTime, @EquipName, @EquipRarity, @EquipLevel, @WeaponName, @WeaponRarity, @WeaponLevel, @ClientIp, @ActionName, @CardType, @ItemName);
            """, items, transaction);
        transaction.Commit();
        return Count(con, "ZZZQueryItem", uid, type);
    }

    public async Task<(long Add, long Sub)> UpdateZZZQueryItemsAsync(
        ZZZQueryType type, IProgress<int>? progress = null, bool all = false, CancellationToken cancellationToken = default)
    {
        _client.EnsureInitialized();
        long uid = _client.UserInfo?.Uid ?? 0;
        long lastId = GetZZZLastId(uid, type);
        long endId = 0;
        var items = new List<ZZZQueryItem>(PageSize);

        for (int page = 1; ; page++)
        {
            progress?.Report(page);
            var pageItems = await _client.GetZZZQueryItemsAsync(type, endId, PageSize, null, null, cancellationToken).ConfigureAwait(false);
            items.AddRange(pageItems);
            if (pageItems.Count < PageSize)
            {
                break;
            }

            endId = pageItems[^1].Id;
            if (!all && endId <= lastId)
            {
                break;
            }
        }

        InsertZZZQueryItems(uid, type, items, all);
        return GetZZZQueryItemsNumSum(uid, type);
    }

    #endregion


    /// <summary>
    /// <c>yyyy-MM</c> prefixes of the months the given timestamps fall into.
    /// </summary>
    /// <remarks>
    /// "Update all" deletes by month prefix rather than by id so a record the server later corrected
    /// replaces the stored copy; the column is a text timestamp, so <c>LIKE 'yyyy-MM%'</c> is the index
    /// free way to do it.
    /// </remarks>
    private static IEnumerable<string> Months(IEnumerable<DateTime> timestamps)
        => timestamps
            .Select(time => $"{time.Year}-{time.Month:D2}")
            .Distinct()
            .ToList();

    private static int Count(System.Data.IDbConnection con, string table, long uid, object type)
        => con.QueryFirstOrDefault<int>(
            $"SELECT COUNT(*) FROM {table} WHERE Uid=@uid AND Type=@type;", new { uid, type });
}
