using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Dapper;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

/// <summary>
/// Export is the inverse of import: what goes out must come back in without loss.
/// </summary>
[Collection("database")]
public class UigfExporterTests
{
    private static string NewDatabase()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        StarwardDatabase.SetDatabase(folder);
        return folder;
    }

    private const string Sample = """
        {
          "info": { "version": "v4.2" },
          "hk4e": [ { "uid": 100000001, "lang": "zh-cn", "list": [
            { "id": "1002", "gacha_type": "301", "name": "阿莫斯之弓", "item_type": "武器", "rank_type": "5", "time": "2024-01-03 03:05:05", "item_id": "15503", "count": "1" },
            { "id": "1001", "gacha_type": "301", "name": "天空之翼", "item_type": "武器", "rank_type": "5", "time": "2024-01-02 03:04:05", "item_id": "15502", "count": "1" } ] } ],
          "hkrpg": [ { "uid": 200000002, "list": [ { "id": "2001", "gacha_id": "2002", "gacha_type": "11", "name": "银河铁道之夜", "item_type": "光锥", "rank_type": "5", "time": "2024-02-02 03:04:05", "item_id": "23000", "count": "1" } ] } ]
        }
        """;

    [Fact]
    public void Round_trips_through_a_file()
    {
        NewDatabase();
        UigfImporter.ImportFromJson(Sample);

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json");
        int written = UigfExporter.Export(file);
        Assert.Equal(3, written);

        // Fresh tables: only the file can carry the records across.
        NewDatabase();
        using (var conn = StarwardDatabase.CreateConnection())
        {
            Assert.Equal(0, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem"));
        }

        var result = UigfImporter.Import(file);
        Assert.Equal(2, result.Genshin);
        Assert.Equal(1, result.StarRail);

        using (var conn = StarwardDatabase.CreateConnection())
        {
            Assert.Equal("天空之翼", conn.ExecuteScalar<string>("SELECT Name FROM GenshinGachaItem WHERE Id = 1001"));
            Assert.Equal("2024-01-02 03:04:05", conn.ExecuteScalar<string>("SELECT Time FROM GenshinGachaItem WHERE Id = 1001"));
        }
    }

    [Fact]
    public void Star_Rail_rows_write_their_banner_id_back()
    {
        NewDatabase();
        UigfImporter.ImportFromJson(Sample);

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json");
        UigfExporter.Export(file);

        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        System.Text.Json.JsonElement item = doc.RootElement.GetProperty("hkrpg")[0].GetProperty("list")[0];
        Assert.Equal("2002", item.GetProperty("gacha_id").GetString());

        // Other games have no such field, so they must not grow one.
        System.Text.Json.JsonElement genshin = doc.RootElement.GetProperty("hk4e")[0].GetProperty("list")[0];
        Assert.False(genshin.TryGetProperty("gacha_id", out _));
    }


    [Fact]
    public void Writes_v4_with_the_keys_other_tools_expect()
    {
        NewDatabase();
        UigfImporter.ImportFromJson(Sample);

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json");
        UigfExporter.Export(file);

        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var root = doc.RootElement;
        Assert.Equal("v4.2", root.GetProperty("info").GetProperty("version").GetString());
        Assert.Equal("Starward", root.GetProperty("info").GetProperty("export_app").GetString());

        var archive = root.GetProperty("hk4e")[0];
        Assert.Equal("100000001", archive.GetProperty("uid").GetString());
        Assert.Equal("zh-cn", archive.GetProperty("lang").GetString());

        // Newest first, and ids stay strings: that is the shape every reader in this space parses.
        var first = archive.GetProperty("list")[0];
        Assert.Equal("1002", first.GetProperty("id").GetString());
        Assert.Equal("301", first.GetProperty("gacha_type").GetString());
    }

    [Fact]
    public void Can_export_one_account_only()
    {
        NewDatabase();
        UigfImporter.ImportFromJson(Sample);

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json");
        Assert.Equal(2, UigfExporter.Export(file, new long[] { 100000001 }));

        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal(1, doc.RootElement.GetProperty("hk4e").GetArrayLength());
        Assert.Equal(0, doc.RootElement.GetProperty("hkrpg").GetArrayLength());
    }

    [Fact]
    public void An_empty_database_produces_an_empty_but_valid_file()
    {
        NewDatabase();

        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".json");
        Assert.Equal(0, UigfExporter.Export(file));

        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal(0, doc.RootElement.GetProperty("hk4e").GetArrayLength());
        Assert.Equal(0, doc.RootElement.GetProperty("nap").GetArrayLength());
    }
}
