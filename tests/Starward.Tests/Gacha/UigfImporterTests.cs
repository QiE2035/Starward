using System;
using System.IO;
using System.Linq;
using Dapper;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

/// <summary>
/// UIGF import: the file path must behave like a capture would, and importing twice must be idempotent.
/// </summary>
[Collection("database")]
public class UigfImporterTests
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
          "info": { "version": "v4.2", "export_app": "Starward" },
          "hk4e": [
            {
              "uid": 100000001,
              "lang": "zh-cn",
              "list": [
                { "id": "1001", "gacha_type": "301", "name": "天空之翼", "item_type": "武器", "rank_type": "5", "time": "2024-01-02 03:04:05", "item_id": "15502", "count": "1" },
                { "id": "1002", "gacha_type": "301", "name": "阿莫斯之弓", "item_type": "武器", "rank_type": "5", "time": "2024-01-02 03:05:05", "item_id": "15503", "count": "1" }
              ]
            }
          ],
          "hkrpg": [
            { "uid": 200000002, "list": [ { "id": "2001", "gacha_id": "2002", "gacha_type": "11", "name": "银河铁道之夜", "item_type": "光锥", "rank_type": "5", "time": "2024-02-02 03:04:05", "item_id": "23000", "count": "1" } ] }
          ],
          "nap": [
            { "uid": 300000003, "list": [ { "id": "3001", "gacha_type": "2", "name": "音擎", "item_type": "音擎", "rank_type": "4", "time": "2024-03-02 03:04:05", "item_id": "10001", "count": "1" } ] }
          ],
          "hk4e_ugc": [
            { "uid": 100000001, "list": [ { "id": "4001", "region": "cn_gf01", "op_gacha_type": 1, "schedule_id": 7, "item_type": "角色", "item_id": "10001", "item_name": "千星", "rank_type": "5", "is_up": true, "time": "2024-04-02 03:04:05" } ] }
          ]
        }
        """;

    [Fact]
    public void Star_Rail_items_keep_the_banner_they_were_pulled_from()
    {
        NewDatabase();

        UigfImporter.ImportFromJson(Sample);

        using var conn = StarwardDatabase.CreateConnection();
        (long Id, long GachaId) row = conn.QuerySingle<(long, long)>(
            "SELECT Id, GachaId FROM StarRailGachaItem WHERE Id = 2001;");
        Assert.Equal(2001, row.Id);
        Assert.Equal(2002, row.GachaId);
    }


    [Fact]
    public void Star_Rail_items_without_a_banner_id_read_as_unknown()
    {
        NewDatabase();

        UigfImporter.ImportFromJson("""
            { "info": { "version": "v4.1" },
              "hkrpg": [ { "uid": 200000002, "list": [ { "id": "2003", "gacha_type": "1", "name": "锋镝", "item_type": "光锥", "rank_type": "3", "time": "2024-02-03 03:04:05", "item_id": "20000", "count": "1" } ] } ] }
            """);

        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(0, conn.ExecuteScalar<long>("SELECT GachaId FROM StarRailGachaItem WHERE Id = 2003;"));
    }


    [Fact]
    public void Imports_every_game_into_its_own_table()
    {
        NewDatabase();

        var result = UigfImporter.ImportFromJson(Sample);

        Assert.Equal(2, result.Genshin);
        Assert.Equal(1, result.StarRail);
        Assert.Equal(1, result.ZZZ);
        Assert.Equal(1, result.Beyond);
        Assert.Equal(5, result.Total);
        Assert.Equal(new long[] { 100000001, 200000002, 300000003 }, result.Uids);

        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(2, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem"));
        Assert.Equal("天空之翼", conn.ExecuteScalar<string>("SELECT Name FROM GenshinGachaItem WHERE Id = 1001"));
        Assert.Equal("2024-01-02 03:04:05", conn.ExecuteScalar<string>("SELECT Time FROM GenshinGachaItem WHERE Id = 1001"));
        Assert.Equal(1, conn.ExecuteScalar<long>("SELECT IsUp FROM GenshinBeyondGachaItem"));
    }

    [Fact]
    public void Importing_the_same_file_twice_does_not_grow_the_tables()
    {
        NewDatabase();

        UigfImporter.ImportFromJson(Sample);
        UigfImporter.ImportFromJson(Sample);

        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(2, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem"));
        Assert.Equal(1, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM StarRailGachaItem"));
    }

    [Fact]
    public void A_newer_file_corrects_a_row_instead_of_duplicating_it()
    {
        NewDatabase();
        UigfImporter.ImportFromJson(Sample);

        // Same id, corrected name: the export was wrong the first time.
        string corrected = Sample.Replace("天空之翼", "天空之翼（改名）");
        UigfImporter.ImportFromJson(corrected);

        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(2, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem"));
        Assert.Equal("天空之翼（改名）", conn.ExecuteScalar<string>("SELECT Name FROM GenshinGachaItem WHERE Id = 1001"));
    }

    [Fact]
    public void Rows_without_uid_or_id_are_skipped()
    {
        NewDatabase();

        var result = UigfImporter.ImportFromJson("""
            { "hk4e": [ { "uid": 0, "list": [ { "id": "1", "name": "x" } ] }, { "uid": 100, "list": [ { "id": "0", "name": "y" } ] } ] }
            """);

        Assert.Equal(0, result.Genshin);
        Assert.True(result.IsEmpty);
    }

    [Fact]
    public void An_unknown_game_key_is_ignored()
    {
        NewDatabase();

        // A file from a newer exporter: extra top level keys must not break the import.
        string json = Sample.Replace("\"hk4e_ugc\"", "\"nshm\": [], \"future\": [], \"hk4e_ugc\"");
        var result = UigfImporter.ImportFromJson(json);

        Assert.Equal(5, result.Total);
    }

    [Fact]
    public void A_file_that_is_not_json_reports_what_is_wrong()
    {
        NewDatabase();

        var ex = Assert.Throws<InvalidDataException>(() => UigfImporter.ImportFromJson("not json"));

        Assert.Contains("UIGF", ex.Message);
    }

    [Fact]
    public void A_missing_path_says_so()
    {
        NewDatabase();

        Assert.Throws<FileNotFoundException>(() => UigfImporter.Import("/nonexistent/uigf.json"));
    }
}
