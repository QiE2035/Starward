using System.Text.Json;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;

namespace Starward.Linux.Accounts;

/// <summary>
/// Stores account snapshots in the <c>GameAccount</c> table, the same table the Windows build uses.
/// </summary>
/// <remarks>
/// <para>
/// The upstream column layout is kept: <c>Value</c> is the raw <c>MIHOYOSDK_ADL_*</c> blob, so a
/// database written here stays readable by Starward on Windows and the other way round. The
/// snapshot's extra sections are a Linux-side superset and live in <c>KVT</c> under
/// <see cref="SectionsPrefix"/>; both rows are written in one transaction, so a snapshot is never
/// half-saved.
/// </para>
/// <para>
/// Account names are user data: the Windows build keeps them in <c>Name</c>, and so do we.
/// </para>
/// </remarks>
public sealed class GameAccountRepository
{
    internal const string SectionsPrefix = "GameAccount.Sections.";

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = false };

    /// <summary>Save or replace a snapshot; the newest capture for a blob wins.</summary>
    public void Upsert(WineAccountSnapshot snapshot, byte[]? adl)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();

        con.Execute("""
            INSERT OR REPLACE INTO GameAccount (SHA256, GameBiz, Uid, Name, Value, Time)
            VALUES (@Sha256, @GameBiz, @Uid, @Name, @Value, @Time);
            """, new
        {
            snapshot.Sha256,
            GameBiz = snapshot.Biz,
            snapshot.Uid,
            Name = snapshot.Name ?? "",
            Value = adl is null or { Length: 0 } ? JsonSerializer.SerializeToUtf8Bytes(snapshot.Sections, SerializerOptions) : adl,
            Time = snapshot.CapturedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff"),
        }, transaction);

        con.Execute("""
            INSERT INTO KVT (Key, Value, Time) VALUES (@key, @value, @time)
            ON CONFLICT (Key) DO UPDATE SET Value = @value, Time = @time;
            """, new
        {
            key = SectionsPrefix + snapshot.Sha256,
            value = JsonSerializer.Serialize(snapshot.Sections, SerializerOptions),
            time = snapshot.CapturedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff"),
        }, transaction);

        transaction.Commit();
    }

    /// <summary>Snapshots saved for one game, newest first.</summary>
    public IReadOnlyList<WineAccountSnapshot> List(GameBiz biz)
    {
        using var con = StarwardDatabase.CreateConnection();
        var rows = con.Query<AccountRow>("""
            SELECT SHA256, GameBiz, Uid, Name, Value, Time FROM GameAccount
            WHERE GameBiz = @biz ORDER BY Time DESC;
            """, new { biz = biz.Value }).AsList();

        var result = new List<WineAccountSnapshot>(rows.Count);
        foreach (var row in rows)
        {
            result.Add(ToSnapshot(row, con));
        }

        return result;
    }

    public WineAccountSnapshot? Find(string sha256)
    {
        using var con = StarwardDatabase.CreateConnection();
        var row = con.QueryFirstOrDefault<AccountRow>(
            "SELECT SHA256, GameBiz, Uid, Name, Value, Time FROM GameAccount WHERE SHA256 = @sha256;", new { sha256 });
        return row is null ? null : ToSnapshot(row, con);
    }

    public bool Delete(string sha256)
    {
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();
        int rows = con.Execute("DELETE FROM GameAccount WHERE SHA256 = @sha256;", new { sha256 }, transaction);
        con.Execute("DELETE FROM KVT WHERE Key = @key;", new { key = SectionsPrefix + sha256 }, transaction);
        transaction.Commit();
        return rows > 0;
    }

    /// <summary>Distinct non-zero UIDs known for a game, for the UID suggestions in the UI.</summary>
    public IReadOnlyList<long> SuggestUids(GameBiz biz)
    {
        using var con = StarwardDatabase.CreateConnection();
        return con.Query<long>("""
            SELECT DISTINCT Uid FROM GameAccount WHERE GameBiz = @biz AND Uid > 0 ORDER BY Uid;
            """, new { biz = biz.Value }).AsList();
    }

    private static WineAccountSnapshot ToSnapshot(AccountRow row, Microsoft.Data.Sqlite.SqliteConnection con)
    {
        string? json = con.QueryFirstOrDefault<string>("SELECT Value FROM KVT WHERE Key = @key;",
            new { key = SectionsPrefix + row.SHA256 });

        Dictionary<string, string> sections = [];
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                sections = JsonSerializer.Deserialize<Dictionary<string, string>>(json, SerializerOptions) ?? [];
            }
            catch (JsonException)
            {
                // A snapshot saved by an older build has no sections; the ADL blob alone still restores.
            }
        }

        var biz = new GameBiz(row.GameBiz);
        return new WineAccountSnapshot(
            Biz: biz.Value,
            Uid: row.Uid,
            Name: row.Name ?? "",
            Sha256: row.SHA256,
            CapturedAt: ParseTime(row.Time),
            Sections: sections);
    }

    private static DateTimeOffset ParseTime(string? text)
        => DateTime.TryParse(text, out var time) ? new DateTimeOffset(time, TimeSpan.Zero) : DateTimeOffset.UnixEpoch;

    private sealed class AccountRow
    {
        public string SHA256 { get; set; } = "";
        public string? GameBiz { get; set; }
        public long Uid { get; set; }
        public string? Name { get; set; }
        public byte[]? Value { get; set; }
        public string? Time { get; set; }
    }
}
