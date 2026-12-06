using Starward.Core;
using Starward.Linux.Accounts;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Linux.Tests.Registry;

/// <summary>
/// Wine writes non-ASCII key names escaped; the same file must be found by its plain name and
/// restored byte for byte.
/// </summary>
public class WineRegistryEscapedKeyTests
{
    // Shape taken from a real prefix: the game hive is stored as \x539f\x795e.
    private const string Source = """
        WINE REGISTRY Version 2
        ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

        [Software\\miHoYo\\\x539f\x795e] 1795560444
        #time=1d9c4a2b3c4d5e6
        "MIHOYOSDK_ADL_PROD_CN_h3123967166"=hex:47,4b,30,51
        "__LastUid___h2153286551"=hex:35,30,31,30,35,31,31,35,32,00

        [Software\\miHoYoSDK] 1700000000
        #time=1d9c4a2b3c4d5e7
        "MIHOYOSDK_ADL_0"=hex:50,79
        """;

    [Fact]
    public void Escaped_section_is_found_by_its_plain_name()
    {
        var file = WineRegistryFile.Parse(Source);
        var biz = new GameBiz(GameBiz.hk4e_cn);

        var section = file.FindSection(WineAccountRegistry.GetSectionKey(biz));

        Assert.NotNull(section);
        Assert.Equal(501051152, WineAccountRegistry.GetUid(section!, biz));
    }

    [Fact]
    public void Escape_key_escapes_non_ascii()
    {
        Assert.Equal(@"Software\\miHoYo\\\x539f\x795e", WineRegistryText.EscapeKey(@"Software\miHoYo\原神"));
    }

    [Fact]
    public void Capture_and_restore_is_byte_identical()
    {
        var biz = new GameBiz(GameBiz.hk4e_cn);
        var file = WineRegistryFile.Parse(Source);
        var snapshot = WineAccountRegistry.Capture(file, biz, "主号");
        Assert.True(snapshot.Sha256.Length == 64);

        file.SetBinary(WineAccountRegistry.GetSectionKey(biz), "MIHOYOSDK_ADL_PROD_CN_h3123967166", [0x00]);
        Assert.NotEqual(snapshot.Sha256, WineAccountRegistry.Capture(file, biz).Sha256);

        WineAccountRegistry.Apply(file, snapshot);
        Assert.Equal(Source, file.Serialize());
        Assert.Equal(snapshot.Sha256, WineAccountRegistry.Capture(file, biz).Sha256);
    }
}
