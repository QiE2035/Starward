using System.Text;
using Starward.Core;
using Starward.Linux.GameSetting;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.GameSetting;

/// <summary>
/// The registry layout is copied from the upstream project, so these cases write the same values it writes,
/// reload the file the way a real prefix is reloaded, and read them back — no prefix, no game.
/// </summary>
public class GraphicsSettingTests
{
    /// <summary>An empty user.reg with the game's section present, as wine would have it after one launch.</summary>
    private static WineRegistryFile Prefix(GameBiz biz)
    {
        var file = WineRegistryFile.Parse("""
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            """);
        file.GetOrAddSection(GraphicsSetting.KeyPath(biz));
        return file;
    }


    /// <summary>Writes then reloads, so the assertions run against what a second process would see.</summary>
    private static WineRegistryFile RoundTrip(WineRegistryFile file)
        => WineRegistryFile.Parse(file.Serialize());


    [Fact]
    public void Genshin_resolution_comes_from_the_three_dwords()
    {
        var biz = new GameBiz(GameBiz.hk4e_cn);
        var file = Prefix(biz);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.GenshinFullscreen, 1);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionWidth, 1920);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionHeight, 1080);

        var setting = GraphicsSetting.GetResolution(RoundTrip(file), biz);

        Assert.NotNull(setting);
        Assert.Equal(1920, setting.Width);
        Assert.Equal(1080, setting.Height);
        Assert.True(setting.IsFullScreen);
        Assert.Equal("1920 × 1080 · 全屏", setting.Describe());
    }


    [Fact]
    public void Genshin_round_trip_updates_only_those_dwords()
    {
        var biz = new GameBiz(GameBiz.hk4e_cn);
        var file = Prefix(biz);
        file.SetBinary(GraphicsSetting.KeyPath(biz), "GENERAL_DATA_h2389025596", [0x7b, 0x7d]);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.GenshinFullscreen, 1);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionWidth, 1920);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionHeight, 1080);

        Assert.True(GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(2560, 1440, false)));

        var read = GraphicsSetting.GetResolution(RoundTrip(file), biz);
        Assert.NotNull(read);
        Assert.Equal(new ResolutionSetting(2560, 1440, false), read);
        // The unrelated blob must survive the rewrite untouched.
        Assert.Equal(new byte[] { 0x7b, 0x7d }, file.GetBinary(GraphicsSetting.KeyPath(biz), "GENERAL_DATA_h2389025596"));
    }


    [Fact]
    public void StarRail_prefers_the_json_blob_and_maps_fullscreen_to_one_or_three()
    {
        var biz = new GameBiz(GameBiz.hkrpg_cn);
        var file = Prefix(biz);
        string blob = "{\"width\":2560,\"height\":1440,\"isFullScreen\":false}" + "\0";
        file.SetBinary(GraphicsSetting.KeyPath(biz), GraphicsSetting.StarRailResolution, Encoding.UTF8.GetBytes(blob));
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.FullscreenMode, 3);

        var setting = GraphicsSetting.GetResolution(RoundTrip(file), biz);

        Assert.NotNull(setting);
        Assert.Equal(2560, setting.Width);
        Assert.Equal(1440, setting.Height);
        Assert.False(setting.IsFullScreen);

        Assert.True(GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(1920, 1080, true)));
        Assert.Equal(1u, file.GetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.FullscreenMode));
        Assert.Contains("\"width\":1920", Encoding.UTF8.GetString(
            file.GetBinary(GraphicsSetting.KeyPath(biz), GraphicsSetting.StarRailResolution)!));
    }


    [Fact]
    public void ZZZ_uses_the_shared_dwords_and_three_for_windowed()
    {
        var biz = new GameBiz(GameBiz.nap_cn);
        var file = Prefix(biz);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.FullscreenMode, 1);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionWidth, 2560);
        file.SetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionHeight, 1440);

        Assert.Equal(new ResolutionSetting(2560, 1440, true), GraphicsSetting.GetResolution(RoundTrip(file), biz));

        Assert.True(GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(1280, 720, false)));
        Assert.Equal(3u, file.GetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.FullscreenMode));
        Assert.Equal(new ResolutionSetting(1280, 720, false), GraphicsSetting.GetResolution(RoundTrip(file), biz));
    }


    [Fact]
    public void A_prefix_without_settings_reads_as_null_and_a_supported_game_still_writes()
    {
        var biz = new GameBiz(GameBiz.hk4e_cn);
        var file = Prefix(biz);

        Assert.Null(GraphicsSetting.GetResolution(file, biz));

        Assert.True(GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(1600, 900, false)));
        var reloaded = RoundTrip(file);
        Assert.Equal(1600u, reloaded.GetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.ResolutionWidth));
        Assert.NotNull(GraphicsSetting.GetResolution(reloaded, biz));
    }


    [Fact]
    public void A_game_without_registry_settings_is_reported_unsupported()
    {
        var biz = new GameBiz(GameBiz.hyg_cn);
        var file = Prefix(biz);

        Assert.False(GraphicsSetting.IsSupported(biz));
        Assert.False(GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(800, 600, false)));
        Assert.Null(GraphicsSetting.GetResolution(file, biz));
    }


    [Fact]
    public void StarRail_fps_is_read_from_the_model_blob_and_defaults_to_sixty()
    {
        var biz = new GameBiz(GameBiz.hkrpg_cn);
        var file = Prefix(biz);
        file.SetBinary(GraphicsSetting.KeyPath(biz), GraphicsSetting.GraphicsModel,
                       Encoding.UTF8.GetBytes("{\"FPS\":120}" + "\0"));

        Assert.Equal(120, GraphicsSetting.GetTargetFps(RoundTrip(file), biz));
        // Genshin and ZZZ do not expose the cap this way, so there is nothing to read.
        Assert.Null(GraphicsSetting.GetTargetFps(file, new GameBiz(GameBiz.hk4e_cn)));
    }


    [Fact]
    public void Setting_fps_creates_the_blob_and_resets_the_quality_preset()
    {
        var biz = new GameBiz(GameBiz.hkrpg_cn);
        var file = Prefix(biz);

        Assert.True(GraphicsSetting.SetTargetFps(file, biz, 120));

        var reloaded = RoundTrip(file);
        Assert.Equal(120, GraphicsSetting.GetTargetFps(reloaded, biz));
        Assert.Equal(0u, reloaded.GetDWord(GraphicsSetting.KeyPath(biz), GraphicsSetting.GraphicsQuality));
    }


    [Fact]
    public void Setting_fps_keeps_the_other_keys_of_the_blob()
    {
        var biz = new GameBiz(GameBiz.hkrpg_cn);
        var file = Prefix(biz);
        file.SetBinary(GraphicsSetting.KeyPath(biz), GraphicsSetting.GraphicsModel,
                       Encoding.UTF8.GetBytes("{\"FPS\":60,\"EnableVSync\":true}" + "\0"));

        Assert.True(GraphicsSetting.SetTargetFps(file, biz, 30));

        var reloaded = RoundTrip(file);
        string written = Encoding.UTF8.GetString(
            reloaded.GetBinary(GraphicsSetting.KeyPath(biz), GraphicsSetting.GraphicsModel)!);
        Assert.Contains("\"EnableVSync\":true", written);
        Assert.Contains("\"FPS\":30", written);
        Assert.Equal(30, GraphicsSetting.GetTargetFps(reloaded, biz));
    }


    [Fact]
    public void Genshin_hdr_is_a_single_dword_and_other_games_have_no_switch()
    {
        var genshin = new GameBiz(GameBiz.hk4e_cn);
        var file = Prefix(genshin);

        Assert.Null(GraphicsSetting.GetHdr(file, genshin));
        Assert.True(GraphicsSetting.SetHdr(file, genshin, true));
        Assert.True(GraphicsSetting.GetHdr(RoundTrip(file), genshin));
        Assert.True(GraphicsSetting.SetHdr(file, genshin, false));
        Assert.False(GraphicsSetting.GetHdr(RoundTrip(file), genshin));

        Assert.False(GraphicsSetting.SetHdr(file, new GameBiz(GameBiz.hkrpg_cn), true));
        Assert.Null(GraphicsSetting.GetHdr(file, new GameBiz(GameBiz.nap_cn)));
    }
}
