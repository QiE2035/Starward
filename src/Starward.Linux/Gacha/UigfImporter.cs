using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Starward.Core;
using Starward.Core.Gacha;
using Starward.Core.Gacha.StarRail;
using Starward.Linux.Data;

namespace Starward.Linux.Gacha;

/// <summary>
/// What an import changed, per game, plus the accounts that ended up with rows.
/// </summary>
public sealed record UigfImportResult(int Genshin, int StarRail, int ZZZ, int Beyond, IReadOnlyList<long> Uids)
{
    public int Total => Genshin + StarRail + ZZZ + Beyond;

    public bool IsEmpty => Total == 0;
}

/// <summary>
/// Imports a UIGF v4 file into the local gacha tables.
/// </summary>
/// <remarks>
/// <para>
/// This is the half of gacha that does not need the in-game URL: the file is the interchange format every
/// tool in this space writes, and the tables are the same ones the URL path fills, so an imported account
/// looks exactly like a captured one.
/// </para>
/// <para>
/// Items are written with <c>INSERT OR REPLACE</c> keyed on <c>(uid, id)</c>: importing the same file twice
/// must not grow the tables, and a newer file must correct rows rather than duplicate them.
/// </para>
/// <para>
/// The item shape is the same for all four kinds here, so one deserializer covers them; a file with a game
/// we do not know is ignored rather than rejected, which is what a v4 file from a newer exporter looks like.
/// </para>
/// </remarks>
public static class UigfImporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static UigfImportResult Import(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("找不到 UIGF 文件", filePath);
        }

        return ImportFromJson(File.ReadAllText(filePath));
    }

    public static UigfImportResult ImportFromJson(string json)
    {
        UigfFile? file;
        try
        {
            file = JsonSerializer.Deserialize<UigfFile>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"不是有效的 UIGF 文件：{ex.Message}", ex);
        }

        if (file is null)
        {
            throw new InvalidDataException("不是有效的 UIGF 文件：内容为空");
        }

        int genshin = Write("GenshinGachaItem", file.hk4e);
        int starRail = WriteStarRail(file.hkrpg);
        int zzz = Write("ZZZGachaItem", file.nap);
        int beyond = WriteBeyond(file.hk4e_ugc);

        var uids = (file.hk4e ?? []).Select(x => x.Uid)
            .Concat((file.hkrpg ?? []).Select(x => x.Uid))
            .Concat((file.nap ?? []).Select(x => x.Uid))
            .Where(uid => uid > 0)
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        return new UigfImportResult(genshin, starRail, zzz, beyond, uids);
    }

    private static ItemRow[] Flatten(List<UigfArchive>? archives)
        // UIGF puts the uid and the language on the archive, not on the item, so both are stamped here.
        => (archives ?? [])
            .SelectMany(archive => (archive.List ?? []).Where(item => archive.Uid > 0 && item.Id > 0)
                .Select(item => new ItemRow(
                    archive.Uid,
                    item.Id,
                    item.Name ?? string.Empty,
                    item.Time == default ? string.Empty : item.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                    item.ItemId,
                    item.ItemType ?? string.Empty,
                    item.RankType,
                    item.GachaType,
                    item.Count == 0 ? 1 : item.Count,
                    item.Lang ?? archive.Lang)))
            .ToArray();

    private sealed record ItemRow(
        long Uid,
        long Id,
        string Name,
        string Time,
        int ItemId,
        string ItemType,
        int RankType,
        int GachaType,
        int Count,
        string? Lang);



    /// <summary>
    /// Stores records that came straight from the official API. Unlike an import there is no archive to
    /// borrow the uid from - every item carries its own - and Star Rail keeps the banner id it was pulled from.
    /// </summary>
    public static int Save(GameBiz gameBiz, IEnumerable<GachaLogItem> items)
    {
        var list = items.Where(x => x.Uid != 0 && x.Id != 0).ToArray();
        if (list.Length == 0)
        {
            return 0;
        }

        var rows = list.Select(item => new
        {
            item.Uid,
            item.Id,
            Name = item.Name ?? string.Empty,
            Time = item.Time == default ? string.Empty : item.Time.ToString("yyyy-MM-dd HH:mm:ss"),
            item.ItemId,
            ItemType = item.ItemType ?? string.Empty,
            item.RankType,
            item.GachaType,
            Count = item.Count == 0 ? 1 : item.Count,
            item.Lang,
        }).ToArray();

        string sql = gameBiz.Game switch
        {
            "hk4e" => """
                INSERT OR REPLACE INTO GenshinGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
                VALUES (@Uid, @Id, @Name, @Time, @ItemId, @ItemType, @RankType, @GachaType, @Count, @Lang);
                """,
            "hkrpg" => """
                INSERT OR REPLACE INTO StarRailGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, GachaId, Count, Lang)
                VALUES (@Uid, @Id, @Name, @Time, @ItemId, @ItemType, @RankType, @GachaType, @GachaId, @Count, @Lang);
                """,
            "nap" => """
                INSERT OR REPLACE INTO ZZZGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
                VALUES (@Uid, @Id, @Name, @Time, @ItemId, @ItemType, @RankType, @GachaType, @Count, @Lang);
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(gameBiz), gameBiz.Value, "no wish-history table for this game"),
        };

        using var conn = StarwardDatabase.CreateConnection();
        using var tx = conn.BeginTransaction();
        int written = conn.Execute(sql, rows, tx);
        tx.Commit();
        return written;
    }

    private static int Write(string table, List<UigfArchive>? archives)
    {
        var rows = Flatten(archives);
        if (rows.Length == 0)
        {
            return 0;
        }

        using var conn = StarwardDatabase.CreateConnection();
        using var tx = conn.BeginTransaction();
        int written = conn.Execute($"""
            INSERT OR REPLACE INTO {table} (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
            VALUES (@Uid, @Id, @Name, @Time, @ItemId, @ItemType, @RankType, @GachaType, @Count, @Lang);
            """, rows, tx);
        tx.Commit();
        return written;
    }


    /// <summary>
    /// Star Rail's table carries an extra <c>GachaId</c>: the banner an item was pulled from. UIGF 4 records it as
    /// <c>gacha_id</c>, and files written before that field existed leave it 0, which reads as "banner unknown".
    /// </summary>
    private static int WriteStarRail(List<UigfStarRailArchive>? archives)
    {
        var rows = (archives ?? [])
            .SelectMany(archive => (archive.List ?? []).Where(item => archive.Uid > 0 && item.Id > 0)
                .Select(item => new
                {
                    Uid = archive.Uid,
                    item.Id,
                    Name = item.Name ?? string.Empty,
                    Time = item.Time == default ? string.Empty : item.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                    item.ItemId,
                    ItemType = item.ItemType ?? string.Empty,
                    item.RankType,
                    item.GachaType,
                    item.GachaId,
                    Count = item.Count == 0 ? 1 : item.Count,
                    Lang = item.Lang ?? archive.Lang,
                }))
            .ToArray();
        if (rows.Length == 0)
        {
            return 0;
        }

        using var conn = StarwardDatabase.CreateConnection();
        using var tx = conn.BeginTransaction();
        int written = conn.Execute("""
            INSERT OR REPLACE INTO StarRailGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, GachaId, Count, Lang)
            VALUES (@Uid, @Id, @Name, @Time, @ItemId, @ItemType, @RankType, @GachaType, @GachaId, @Count, @Lang);
            """, rows, tx);
        tx.Commit();
        return written;
    }


    private static int WriteBeyond(List<UigfBeyondArchive>? archives)
    {
        // The uid belongs to the archive, not to each item, so the rows are flattened with it.
        var rows = (archives ?? [])
            .SelectMany(archive => (archive.List ?? []).Where(item => archive.Uid > 0 && item.Id > 0)
                .Select(item => new
                {
                    archive.Uid,
                    item.Id,
                    Region = item.Region ?? string.Empty,
                    item.OpGachaType,
                    item.ScheduleId,
                    ItemType = item.ItemType ?? string.Empty,
                    item.ItemId,
                    ItemName = item.ItemName ?? string.Empty,
                    item.RankType,
                    IsUp = item.IsUp ? 1 : 0,
                    Time = NormalizeTime(item.Time),
                }))
            .ToArray();
        if (rows.Length == 0)
        {
            return 0;
        }

        using var conn = StarwardDatabase.CreateConnection();
        using var tx = conn.BeginTransaction();
        int written = conn.Execute("""
            INSERT OR REPLACE INTO GenshinBeyondGachaItem (Uid, Id, Region, OpGachaType, ScheduleId, ItemType, ItemId, ItemName, RankType, IsUp, Time)
            VALUES (@Uid, @Id, @Region, @OpGachaType, @ScheduleId, @ItemType, @ItemId, @ItemName, @RankType, @IsUp, @Time);
            """, rows, tx);
        tx.Commit();
        return written;
    }


    /// <summary>
    /// Times arrive as "yyyy-MM-dd HH:mm:ss"; anything else is kept as a best effort rather than dropping the row.
    /// </summary>
    private static string NormalizeTime(string? raw)
        => DateTime.TryParse(raw, out var time) ? time.ToString("yyyy-MM-dd HH:mm:ss") : raw ?? string.Empty;


    // ---------------------------------------------------------------- file shape

    private sealed class UigfFile
    {
        [JsonPropertyName("info")] public UigfInfo? Info { get; set; }

        [JsonPropertyName("hk4e")] public List<UigfArchive>? hk4e { get; set; }

        [JsonPropertyName("hkrpg")] public List<UigfStarRailArchive>? hkrpg { get; set; }

        [JsonPropertyName("nap")] public List<UigfArchive>? nap { get; set; }

        [JsonPropertyName("hk4e_ugc")] public List<UigfBeyondArchive>? hk4e_ugc { get; set; }
    }


    private sealed class UigfInfo
    {
        [JsonPropertyName("version")] public string? Version { get; set; }

        [JsonPropertyName("export_app")] public string? ExportApp { get; set; }
    }


    private sealed class UigfArchive
    {
        [JsonPropertyName("uid")] public long Uid { get; set; }

        [JsonPropertyName("lang")] public string? Lang { get; set; }

        [JsonPropertyName("list")] public List<GachaLogItem>? List { get; set; }
    }


    /// <summary>
    /// Star Rail's archive is the same shape as the others, but its items carry <c>gacha_id</c>, the banner they
    /// were pulled from. Typing the list keeps that field instead of dropping it into the base item type.
    /// </summary>
    private sealed class UigfStarRailArchive
    {
        [JsonPropertyName("uid")] public long Uid { get; set; }

        [JsonPropertyName("lang")] public string? Lang { get; set; }

        [JsonPropertyName("list")] public List<StarRailGachaItem>? List { get; set; }
    }


    private sealed class UigfBeyondArchive
    {
        [JsonPropertyName("uid")] public long Uid { get; set; }

        [JsonPropertyName("list")] public List<BeyondItem>? List { get; set; }
    }


    private sealed class BeyondItem
    {
        [JsonPropertyName("id")] public long Id { get; set; }

        [JsonPropertyName("region")] public string? Region { get; set; }

        [JsonPropertyName("op_gacha_type")] public int OpGachaType { get; set; }

        [JsonPropertyName("schedule_id")] public int ScheduleId { get; set; }

        [JsonPropertyName("item_type")] public string? ItemType { get; set; }

        [JsonPropertyName("item_id")] public int ItemId { get; set; }

        [JsonPropertyName("item_name")] public string? ItemName { get; set; }

        [JsonPropertyName("rank_type")] public int RankType { get; set; }

        [JsonPropertyName("is_up")] public bool IsUp { get; set; }

        [JsonPropertyName("time")] public string? Time { get; set; }
    }
}
