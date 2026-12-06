using System;
using System.Linq;
using Starward.Core;
using Starward.Linux.Accounts;
using Starward.Linux.Data;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Linux.Tests.Accounts;

[Collection("database")]
public class GameAccountTests : IDisposable
{
    private const string SectionKey = @"Software\miHoYo\原神";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-acct-" + Guid.NewGuid().ToString("N")[..8]);

    public GameAccountTests()
    {
        Directory.CreateDirectory(_root);
        StarwardDatabase.SetDatabase(_root);
    }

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
    }

    private const string AdlName = "MIHOYOSDK_ADL_PROD_CN_h3123967166";

    private static WineRegistryFile RegistryWithSession(byte[] adl, uint uid = 100200300)
    {
        var file = WineRegistryFile.Parse("""
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            [Software\\miHoYoSDK] 1700000000
            #time=1d9e3f2c8a3b2c4
            """);

        file.SetBinary(SectionKey, AdlName, adl);
        file.SetBinary(SectionKey, "__LastUid___h2153286551", System.Text.Encoding.UTF8.GetBytes($"{uid}\0"));
        return file;
    }

    [Fact]
    public void Save_then_list_roundtrips_the_snapshot()
    {
        var registry = RegistryWithSession([0xAA, 0xBB, 0x01]);
        var service = new GameAccountService(new GameAccountRepository());

        var saved = service.Save(new GameBiz(GameBiz.hk4e_cn), registry, "主号");
        var listed = service.GetAccounts(new GameBiz(GameBiz.hk4e_cn), null);

        var found = Assert.Single(listed);
        Assert.Equal(saved.Sha256, found.Sha256);
        Assert.Equal("主号", found.Name);
        Assert.Contains(SectionKey, found.Sections.Keys);
    }

    [Fact]
    public void Switching_rewrites_the_registry_and_verifies()
    {
        var registry = RegistryWithSession([0xAA, 0xBB, 0x01]);
        var service = new GameAccountService(new GameAccountRepository());
        var saved = service.Save(new GameBiz(GameBiz.hk4e_cn), registry, "主号");

        // Change the live session, then switch back.
        registry.SetBinary(SectionKey, AdlName, [0xCC, 0xDD]);
        var changed = WineAccountRegistry.Capture(registry, new GameBiz(GameBiz.hk4e_cn));
        Assert.NotEqual(saved.Sha256, changed.Sha256);

        Assert.True(service.Switch(new GameBiz(GameBiz.hk4e_cn), registry, saved));
        Assert.Equal(saved.Sha256, WineAccountRegistry.Capture(registry, new GameBiz(GameBiz.hk4e_cn)).Sha256);
    }

    [Fact]
    public void Switching_to_a_snapshot_of_another_game_is_rejected()
    {
        var registry = RegistryWithSession([0xAA, 0xBB, 0x01]);
        var service = new GameAccountService(new GameAccountRepository());
        var saved = service.Save(new GameBiz(GameBiz.hk4e_cn), registry, "主号");

        Assert.Throws<ArgumentException>(() =>
            service.Switch(new GameBiz(GameBiz.hkrpg_cn), registry, saved));
    }

    [Fact]
    public void Delete_removes_the_snapshot_and_its_sections()
    {
        var registry = RegistryWithSession([0xAA, 0xBB, 0x01]);
        var repository = new GameAccountRepository();
        var service = new GameAccountService(repository);
        var saved = service.Save(new GameBiz(GameBiz.hk4e_cn), registry, "小号");

        Assert.True(service.Delete(saved.Sha256));
        Assert.Empty(repository.List(new GameBiz(GameBiz.hk4e_cn)));
        Assert.Null(repository.Find(saved.Sha256));
    }

    [Fact]
    public void Uid_suggestions_skip_zero_and_dedupe()
    {
        var repository = new GameAccountRepository();
        repository.Upsert(Snapshot("A", 123), null);
        repository.Upsert(Snapshot("B", 123), null);
        repository.Upsert(Snapshot("C", 0), null);

        Assert.Equal([123L], repository.SuggestUids(new GameBiz(GameBiz.hk4e_cn)));

        static WineAccountSnapshot Snapshot(string sha, long uid) => new(
            Biz: GameBiz.hk4e_cn,
            Uid: uid,
            Name: sha,
            Sha256: sha,
            CapturedAt: DateTimeOffset.UtcNow,
            Sections: new() { [SectionKey] = "" });
    }
}

/// <summary>
/// The bilibili client names its session blob after the channel
/// (<c>MIHOYOSDK_ADL_PROD_CN_14_0_h4052138443</c> in a real prefix), so capture has to look it up by
/// prefix rather than assume the official-channel name.
/// </summary>
[Collection("database")]
public sealed class BilibiliAdlKeyTests : IDisposable
{
    private const string SectionKey = @"Software\miHoYo\原神";

    private const string BilibiliAdlName = "MIHOYOSDK_ADL_PROD_CN_14_0_h4052138443";

    private const string OfficialAdlName = "MIHOYOSDK_ADL_PROD_CN_h3123967166";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-adl-" + Guid.NewGuid().ToString("N")[..8]);

    public BilibiliAdlKeyTests()
    {
        Directory.CreateDirectory(_root);
        StarwardDatabase.SetDatabase(_root);
    }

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
    }

    private static WineRegistryFile RegistryWithBothChannels()
    {
        var file = WineRegistryFile.Parse("""
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            [Software\\miHoYoSDK] 1700000000
            #time=1d9e3f2c8a3b2c4
            """);
        file.SetBinary(SectionKey, OfficialAdlName, [0x01, 0x02]);
        file.SetBinary(SectionKey, BilibiliAdlName, [0x03, 0x04, 0x05]);
        file.SetBinary(SectionKey, "__LastUid___h2153286551", System.Text.Encoding.UTF8.GetBytes("501051152\0"));
        return file;
    }

    [Fact]
    public void Bilibili_captures_the_channel_blob_not_the_official_one()
    {
        var registry = RegistryWithBothChannels();

        var snapshot = WineAccountRegistry.Capture(registry, new GameBiz(GameBiz.hk4e_bilibili));

        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([0x03, 0x04, 0x05]));
        Assert.Equal(expected, snapshot.Sha256);
        Assert.Equal(501051152, snapshot.Uid);
    }

    [Fact]
    public void The_official_channel_still_captures_its_own_blob()
    {
        var registry = RegistryWithBothChannels();

        var snapshot = WineAccountRegistry.Capture(registry, new GameBiz(GameBiz.hk4e_cn));

        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([0x01, 0x02]));
        Assert.Equal(expected, snapshot.Sha256);
    }

    [Fact]
    public void A_missing_prefix_falls_back_to_the_known_name()
    {
        var section = WineRegistryFile.Parse("""
            WINE REGISTRY Version 2

            [Software\\miHoYo\\原神] 1700000000
            #time=1d9e3f2c8a3b2c4
            "MIHOYOSDK_ADL_PROD_CN_h3123967166"=hex:01,02
            """).FindSection(SectionKey)!;

        Assert.Equal(OfficialAdlName, WineAccountRegistry.ResolveAdlName(section, new GameBiz(GameBiz.hk4e_cn)));
        // No bilibili blob in this file, so the bilibili game falls back to the official name
        // instead of returning something that does not exist.
        Assert.Equal(OfficialAdlName, WineAccountRegistry.ResolveAdlName(section, new GameBiz(GameBiz.hk4e_bilibili)));
    }
}
