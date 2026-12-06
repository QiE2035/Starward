using System;
using System.IO;
using System.Linq;
using System.Text;
using Starward.Core;
using Starward.Linux.GameSetting;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.GameSetting;

public class VoiceLanguageSettingTests
{
    private const string Genshin = @"Software\miHoYo\原神";
    private const string StarRail = @"Software\miHoYo\崩坏：星穹铁道";


    /// <summary>A minimal user.reg body holding one binary value, written the way wine writes them.</summary>
    private static string Registry(string plainSection, string valueName, byte[] payload)
    {
        string hex = BitConverter.ToString(payload).Replace("-", ",").ToLowerInvariant();
        return $"""
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            [{WineRegistryText.EscapeKey(plainSection)}] 1795560444
            #time=1d9c4a2b3c4d5e6
            "{valueName}"=hex:{hex}
            "Foo"="bar"

            """;
    }


    private static byte[] Payload(string json) => [.. Encoding.UTF8.GetBytes(json), 0];


    [Fact]
    public void Genshin_language_is_read_out_of_the_json_blob()
    {
        WineRegistryFile file = WineRegistryFile.Parse(Registry(Genshin, VoiceLanguageSetting.GenshinGeneralData,
            Payload("""{"deviceVoiceLanguageType":2,"otherSetting":true}""")));

        Assert.NotNull(file.FindSection(Genshin));
        Assert.Equal(VoiceLanguage.Japanese, VoiceLanguageSetting.Get(file, new GameBiz(GameBiz.hk4e_cn)));
    }


    [Fact]
    public void Genshin_rewrite_keeps_the_other_json_keys()
    {
        WineRegistryFile file = WineRegistryFile.Parse(Registry(Genshin, VoiceLanguageSetting.GenshinGeneralData,
            Payload("""{"deviceVoiceLanguageType":2,"otherSetting":true,"volume":90}""")));
        GameBiz biz = new(GameBiz.hk4e_cn);

        Assert.True(VoiceLanguageSetting.Set(file, biz, VoiceLanguage.Chinese));

        byte[] stored = file.GetBinary(VoiceLanguageSetting.KeyPath(biz), VoiceLanguageSetting.GenshinGeneralData)!;
        string json = Encoding.UTF8.GetString(stored);
        Assert.EndsWith("\0", json, StringComparison.Ordinal);
        Assert.Contains("\"otherSetting\":true", json);
        Assert.Contains("\"volume\":90", json);
        Assert.Equal(VoiceLanguage.Chinese, VoiceLanguageSetting.Get(file, biz));
    }


    [Fact]
    public void Genshin_blob_that_is_not_json_still_gets_a_usable_value()
    {
        WineRegistryFile file = WineRegistryFile.Parse(Registry(Genshin, VoiceLanguageSetting.GenshinGeneralData,
            Payload("not json at all")));
        GameBiz biz = new(GameBiz.hk4e_cn);

        Assert.Null(VoiceLanguageSetting.Get(file, biz));
        Assert.True(VoiceLanguageSetting.Set(file, biz, VoiceLanguage.English));
        Assert.Equal(VoiceLanguage.English, VoiceLanguageSetting.Get(file, biz));
    }


    [Fact]
    public void StarRail_language_is_a_plain_string()
    {
        WineRegistryFile file = WineRegistryFile.Parse(Registry(StarRail, VoiceLanguageSetting.StarRailAudioLanguage,
            Payload("jp")));
        GameBiz biz = new(GameBiz.hkrpg_cn);

        Assert.NotNull(file.FindSection(StarRail));
        Assert.Equal(VoiceLanguage.Japanese, VoiceLanguageSetting.Get(file, biz));

        Assert.True(VoiceLanguageSetting.Set(file, biz, VoiceLanguage.Korean));
        byte[] stored = file.GetBinary(VoiceLanguageSetting.KeyPath(biz), VoiceLanguageSetting.StarRailAudioLanguage)!;
        Assert.Equal("kr\0", Encoding.UTF8.GetString(stored));
    }


    [Fact]
    public void An_unknown_value_reads_as_null_instead_of_throwing()
    {
        WineRegistryFile file = WineRegistryFile.Parse(Registry(StarRail, VoiceLanguageSetting.StarRailAudioLanguage,
            Payload("xx")));

        Assert.Null(VoiceLanguageSetting.Get(file, new GameBiz(GameBiz.hkrpg_cn)));
    }


    [Fact]
    public void A_game_without_the_setting_is_reported_unsupported()
    {
        WineRegistryFile file = WineRegistryFile.Parse("WINE REGISTRY Version 2\n");
        GameBiz zzz = new(GameBiz.nap_cn);

        Assert.False(VoiceLanguageSetting.IsSupported(zzz));
        Assert.Null(VoiceLanguageSetting.Get(file, zzz));
        Assert.False(VoiceLanguageSetting.Set(file, zzz, VoiceLanguage.Japanese));
    }


    [Fact]
    public void Key_path_drops_the_hive_and_follows_the_channel()
    {
        Assert.Equal(Genshin, VoiceLanguageSetting.KeyPath(new GameBiz(GameBiz.hk4e_cn)));
        Assert.Equal(Genshin, VoiceLanguageSetting.KeyPath(new GameBiz(GameBiz.hk4e_bilibili)));
        Assert.StartsWith(@"Software\", VoiceLanguageSetting.KeyPath(new GameBiz(GameBiz.hk4e_global)));
    }


    [Fact]
    public void Writing_a_real_prefix_changes_only_that_value()
    {
        string source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local/share/anime-game-launcher/prefix/user.reg");
        if (!File.Exists(source))
        {
            return; // the AAGL prefix is a local artifact; the test says nothing without it
        }

        string copy = Path.Combine(Path.GetTempPath(), $"sw-voice-{Guid.NewGuid():N}.reg");
        File.Copy(source, copy);
        try
        {
            WineRegistryFile file = WineRegistryFile.Load(copy);
            GameBiz biz = new(GameBiz.hk4e_bilibili);

            VoiceLanguage? original = VoiceLanguageSetting.Get(file, biz);
            if (original is null)
            {
                return; // this prefix never ran the game, so there is no blob to edit
            }

            VoiceLanguage target = original == VoiceLanguage.Chinese ? VoiceLanguage.Japanese : VoiceLanguage.Chinese;
            Assert.True(VoiceLanguageSetting.Set(file, biz, target));
            Assert.Equal(target, VoiceLanguageSetting.Get(file, biz));

            // One value changes; the rest of the prefix has to survive the rewrite.
            string after = file.Serialize();
            WineRegistryFile reparsed = WineRegistryFile.Parse(after);
            Assert.Equal(target, VoiceLanguageSetting.Get(reparsed, biz));
            Assert.Equal(file.Sections.Count, reparsed.Sections.Count);

            foreach (string key in file.Sections.Select(x => x.Key).Take(50))
            {
                Assert.NotNull(reparsed.FindSection(key));
            }
        }
        finally
        {
            File.Delete(copy);
        }
    }


    private static string Line(string text, string valueName)
        => Array.Find(text.Split('\n'), x => x.StartsWith($"\"{valueName}\"", StringComparison.Ordinal)) ?? string.Empty;
}
