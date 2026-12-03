using Starward.Core;
using Starward.Linux.Accounts;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.Accounts;

public sealed class WineAccountRegistryTests
{
    private const string UserReg = """
WINE REGISTRY Version 2
#arch=win64

[Software\\miHoYoSDK] 1700000000
#time=1db12345
"MIHOYOSDK_ADL_PROD_CN_h3123967166"=hex:aa,bb

[Software\\miHoYo\\原神] 1700000001
#time=1db12346
"MIHOYOSDK_ADL_PROD_CN_h3123967166"=hex:01,02,03,04
"__LastUid___h2153286551"=hex:31,30,30,30,30,30,30,30,31,00

""";

    [Fact]
    public void Captures_account_sections_and_uid()
    {
        var file = WineRegistryFile.Parse(UserReg);
        var snapshot = WineAccountRegistry.Capture(file, new GameBiz(GameBiz.hk4e_cn), "旅行者");

        Assert.Equal(GameBiz.hk4e_cn, snapshot.Biz);
        Assert.Equal("hk4e", snapshot.Game);
        Assert.Equal("cn", snapshot.Server);
        Assert.Equal(100000001, snapshot.Uid);
        Assert.Equal("旅行者", snapshot.Name);
        Assert.Contains(@"Software\miHoYo\原神", snapshot.Sections.Keys);
        Assert.Contains(@"Software\miHoYoSDK", snapshot.Sections.Keys);
        Assert.Equal(64, snapshot.Sha256.Length);
    }

    [Fact]
    public void Applies_snapshot_to_another_registry_file()
    {
        var source = WineRegistryFile.Parse(UserReg);
        var snapshot = WineAccountRegistry.Capture(source, new GameBiz(GameBiz.hk4e_cn));

        var target = WineRegistryFile.Parse("WINE REGISTRY Version 2\n#arch=win64\n\n");
        WineAccountRegistry.Apply(target, snapshot);

        var reparsed = WineRegistryFile.Parse(target.Serialize());
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, reparsed.GetBinary(@"Software\miHoYo\原神", "MIHOYOSDK_ADL_PROD_CN_h3123967166"));
        Assert.Equal(100000001, WineAccountRegistry.GetUid(reparsed.FindSection(@"Software\miHoYo\原神")!, new GameBiz(GameBiz.hk4e_cn)));
    }

    [Fact]
    public void Store_round_trips_snapshots()
    {
        var directory = Path.Combine(Path.GetTempPath(), "starward-accounts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "accounts.json");
            var store = new GameAccountStore(path);
            var snapshot = WineAccountRegistry.Capture(WineRegistryFile.Parse(UserReg), new GameBiz(GameBiz.hk4e_cn), "A");

            store.Upsert(snapshot);
            var loaded = store.Load();

            Assert.Single(loaded);
            Assert.Equal(snapshot.Sha256, loaded[0].Sha256);
            Assert.Equal(snapshot.Uid, loaded[0].Uid);
            Assert.Equal("A", loaded[0].Name);
            Assert.True(store.Remove(snapshot.Sha256));
            Assert.Empty(store.Load());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
