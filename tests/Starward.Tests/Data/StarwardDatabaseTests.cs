using System;
using System.IO;
using Dapper;
using Starward.Linux.Data;
using Xunit;

namespace Starward.Linux.Tests.Data;

[Collection("database")]
public class StarwardDatabaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-db-" + Guid.NewGuid().ToString("N")[..8]);

    public StarwardDatabaseTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void Fresh_database_reaches_current_schema_version()
    {
        StarwardDatabase.SetDatabase(_root);

        Assert.True(StarwardDatabase.IsAvailable);
        Assert.Equal(Path.Combine(_root, "StarwardDatabase.db"), StarwardDatabase.DatabasePath);
        using var con = StarwardDatabase.CreateConnection();
        Assert.Equal(StarwardDatabase.SchemaVersion, con.QueryFirstOrDefault<int>("PRAGMA USER_VERSION;"));
    }

    [Fact]
    public void Schema_version_matches_generated_migration_count()
    {
        Assert.Equal(DatabaseSchema.Migrations.Length, StarwardDatabase.SchemaVersion);
        Assert.Equal(24, StarwardDatabase.SchemaVersion);
    }

    [Fact]
    public void Tables_from_the_upstream_schema_exist()
    {
        StarwardDatabase.SetDatabase(_root);
        using var con = StarwardDatabase.CreateConnection();

        foreach (string table in new[] { "KVT", "GameAccount", "GachaLogUrl", "PlayTimeItem", "PlayTimeStats", "Setting" })
        {
            long count = con.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @table;", new { table });
            Assert.Equal(1, count);
        }
    }

    [Theory]
    [InlineData(42)]
    [InlineData("文本值")]
    public void Key_value_roundtrip_preserves_type<T>(T value)
    {
        StarwardDatabase.SetDatabase(_root);
        StarwardDatabase.SetValue("probe.key", value);

        Assert.True(StarwardDatabase.TryGetValue<T>("probe.key", out var time, out var read));
        Assert.Equal(value, read);
        Assert.True(time > DateTime.Now.AddMinutes(-1));
    }

    [Fact]
    public void Missing_key_returns_default()
    {
        StarwardDatabase.SetDatabase(_root);
        Assert.False(StarwardDatabase.TryGetValue<int>("nope", out _, out _));
        Assert.Equal(7, StarwardDatabase.GetValue("nope", 7));
    }

    [Fact]
    public void Second_open_does_not_rerun_migrations()
    {
        StarwardDatabase.SetDatabase(_root);
        StarwardDatabase.SetValue("keep", 1);

        StarwardDatabase.SetDatabase(_root);

        Assert.Equal(1, StarwardDatabase.GetValue("keep", 0));
        using var con = StarwardDatabase.CreateConnection();
        Assert.Equal(StarwardDatabase.SchemaVersion, con.QueryFirstOrDefault<int>("PRAGMA USER_VERSION;"));
    }

    [Fact]
    public void Backup_produces_an_openable_copy()
    {
        StarwardDatabase.SetDatabase(_root);
        StarwardDatabase.SetValue("backup.key", "value");
        string backup = Path.Combine(_root, "backup.db");

        StarwardDatabase.BackupDatabase(backup);

        Assert.True(File.Exists(backup));
        using var con = new Microsoft.Data.Sqlite.SqliteConnection($"DataSource={backup}; Pooling=False;");
        con.Open();
        Assert.Equal(1, con.ExecuteScalar<long>("SELECT COUNT(*) FROM KVT WHERE Key = 'backup.key';"));
    }

    [Fact]
    public void Missing_folder_leaves_service_unavailable()
    {
        StarwardDatabase.Reset();
        StarwardDatabase.SetDatabase(Path.Combine(_root, "does-not-exist"));
        Assert.False(StarwardDatabase.IsAvailable);
    }
}
