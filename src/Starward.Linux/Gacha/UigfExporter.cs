using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Starward.Linux.Data;

namespace Starward.Linux.Gacha;

/// <summary>
/// Writes the local gacha tables back out as a UIGF v4 file.
/// </summary>
/// <remarks>
/// <para>
/// The counterpart to <see cref="UigfImporter"/>: what one tool imports must be exportable again, otherwise a
/// user who moves to this build can never leave it. The output is plain v4 with no private extension keys,
/// so any reader in this space can take it.
/// </para>
/// <para>
/// Star Rail rows carry a banner id the format cannot express, so it is dropped on the way out rather than
/// written under an invented key; a reader that needs banners gets them from the API, not from the file.
/// </para>
/// </remarks>
public static class UigfExporter
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <param name="uids">Accounts to export; empty means every account in the tables.</param>
    /// <returns>How many items were written.</returns>
    public static int Export(string filePath, IReadOnlyCollection<long>? uids = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var selected = uids is { Count: > 0 } ? new HashSet<long>(uids) : null;

        var root = Map();
        root["hk4e"] = Archives(GenshinRows(selected), "GenshinGachaItem");
        root["hkrpg"] = Archives(StarRailRows(selected), "StarRailGachaItem", withBanner: true);
        root["nap"] = Archives(ZZZRows(selected), "ZZZGachaItem");

        int total = root["hk4e"]!.AsArray().Sum(x => x!["list"]!.AsArray().Count)
                  + root["hkrpg"]!.AsArray().Sum(x => x!["list"]!.AsArray().Count)
                  + root["nap"]!.AsArray().Sum(x => x!["list"]!.AsArray().Count);

        File.WriteAllText(filePath, root.ToJsonString(Options));
        return total;
    }

    private static JsonObject Map() => new()
    {
        ["info"] = new JsonObject
        {
            ["export_timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            ["export_app"] = "Starward",
            ["export_app_version"] = "linux",
            ["version"] = "v4.2",
        },
    };


    // ------------------------------------------------------------- table reads

    /// <summary>
    /// A row as SQLite returns it. Mutable with settable properties because that is what Dapper can
    /// materialise without a matching constructor.
    /// </summary>
    private sealed class Row
    {
        public long Uid { get; set; }
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public long ItemId { get; set; }
        public string ItemType { get; set; } = string.Empty;
        public long RankType { get; set; }
        public long GachaType { get; set; }
        public long GachaId { get; set; }
        public long Count { get; set; }
        public string? Lang { get; set; }
    }

    private static IEnumerable<Row> GenshinRows(HashSet<long>? uids)
        => Read("GenshinGachaItem", uids);

    private static List<Row> StarRailRows(HashSet<long>? uids)
    {
        using var conn = StarwardDatabase.CreateConnection();
        string where = uids is null ? string.Empty : "WHERE Uid IN @uids";
        return conn.Query<Row>($"""
            SELECT Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, GachaId, Count, Lang
            FROM StarRailGachaItem {where}
            ORDER BY Uid, Time DESC, Id DESC;
            """, new { uids = uids?.ToArray() }).AsList();
    }

    private static IEnumerable<Row> ZZZRows(HashSet<long>? uids)
        => Read("ZZZGachaItem", uids);

    private static List<Row> Read(string table, HashSet<long>? uids)
    {
        using var conn = StarwardDatabase.CreateConnection();
        string where = uids is null ? string.Empty : "WHERE Uid IN @uids";
        return conn.Query<Row>($"""
            SELECT Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang
            FROM {table} {where}
            ORDER BY Uid, Time DESC, Id DESC;
            """, new { uids = uids?.ToArray() }).AsList();
    }


    // ------------------------------------------------------------- file shape

    private static JsonArray Archives(IEnumerable<Row> rows, string table, bool withBanner = false)
    {
        var archives = new JsonArray();
        foreach (var group in rows.GroupBy(x => x.Uid))
        {
            var list = new JsonArray();
            foreach (var row in group)
            {
                var item = new JsonObject
                {
                    ["uid"] = row.Uid.ToString(),
                    ["id"] = row.Id.ToString(),
                    ["gacha_type"] = row.GachaType.ToString(),
                    ["name"] = row.Name,
                    ["item_type"] = row.ItemType,
                    ["rank_type"] = row.RankType.ToString(),
                    ["time"] = row.Time,
                    ["item_id"] = row.ItemId.ToString(),
                    ["count"] = row.Count.ToString(),
                    ["lang"] = row.Lang ?? "zh-cn",
                };
                if (withBanner)
                {
                    // Star Rail's items name the banner they came from; writing 0 back would lose it on a round trip.
                    item["gacha_id"] = row.GachaId.ToString();
                }
                list.Add(item);
            }

            archives.Add(new JsonObject
            {
                ["uid"] = group.Key.ToString(),
                ["lang"] = group.FirstOrDefault(x => !string.IsNullOrEmpty(x.Lang))?.Lang ?? "zh-cn",
                ["list"] = list,
            });
        }

        return archives;
    }
}
