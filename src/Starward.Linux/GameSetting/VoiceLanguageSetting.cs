using System;
using System.Text;
using System.Text.Json.Nodes;
using Starward.Core;
using Starward.Linux.Registry;

namespace Starward.Linux.GameSetting;

/// <summary>The four voice-over languages the games ship, in the order the games number them.</summary>
public enum VoiceLanguage
{
    Chinese = 0,
    English = 1,
    Japanese = 2,
    Korean = 3,
}


/// <summary>
/// Reads and writes the chosen voice-over language inside a Wine prefix's <c>user.reg</c>.
/// </summary>
/// <remarks>
/// <para>
/// This is the Linux half of Starward's "game settings" feature. Upstream reads the same two values through
/// <c>Registry.GetValue</c>; here they live in the prefix file we already parse byte-exactly, so nothing needs
/// to run inside the prefix to change a setting.
/// </para>
/// <para>
/// The two games store it differently and both formats have to survive a rewrite:
/// 原神 keeps a JSON blob whose other keys must be preserved, 星穹铁道 keeps a bare NUL-terminated string.
/// 绝区零 exposes neither, so it reports unsupported instead of guessing a key name.
/// </para>
/// </remarks>
public static class VoiceLanguageSetting
{
    /// <summary>原神's <c>GENERAL_DATA</c> blob, which carries <c>deviceVoiceLanguageType</c>.</summary>
    public const string GenshinGeneralData = "GENERAL_DATA_h2389025596";

    /// <summary>星穹铁道's audio language value, a plain <c>cn</c>/<c>en</c>/<c>jp</c>/<c>kr</c> string.</summary>
    public const string StarRailAudioLanguage = "LanguageSettings_LocalAudioLanguage_h882585060";


    /// <summary>True when the game keeps its voice language where this class can reach it.</summary>
    public static bool IsSupported(GameBiz biz) => biz.Game is GameBiz.hk4e or GameBiz.hkrpg;


    /// <summary>The registry key holding the game's settings, without the <c>HKEY_CURRENT_USER\</c> hive.</summary>
    public static string KeyPath(GameBiz biz)
    {
        string path = biz.GetGameRegistryKey();
        const string hive = @"HKEY_CURRENT_USER\";
        return path.StartsWith(hive, StringComparison.OrdinalIgnoreCase) ? path[hive.Length..] : path;
    }


    /// <summary>The current voice language, or null when the game has not written one yet.</summary>
    public static VoiceLanguage? Get(WineRegistryFile file, GameBiz biz)
    {
        ArgumentNullException.ThrowIfNull(file);
        string key = KeyPath(biz);

        if (biz.Game is GameBiz.hk4e)
        {
            byte[]? data = file.GetBinary(key, GenshinGeneralData);
            if (data is null)
            {
                return null;
            }
            string json = Encoding.UTF8.GetString(data).TrimEnd('\0');
            if (json.Length == 0)
            {
                return null;
            }
            try
            {
                JsonNode? node = JsonNode.Parse(json);
                int? value = node?["deviceVoiceLanguageType"]?.GetValue<int>();
                return value is { } lang && Enum.IsDefined(typeof(VoiceLanguage), lang) ? (VoiceLanguage)lang : null;
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException)
            {
                return null;
            }
        }

        if (biz.Game is GameBiz.hkrpg)
        {
            byte[]? data = file.GetBinary(key, StarRailAudioLanguage);
            if (data is null)
            {
                return null;
            }
            return Encoding.UTF8.GetString(data).TrimEnd('\0') switch
            {
                "cn" => VoiceLanguage.Chinese,
                "en" => VoiceLanguage.English,
                "jp" => VoiceLanguage.Japanese,
                "kr" => VoiceLanguage.Korean,
                _ => null,
            };
        }

        return null;
    }


    /// <summary>
    /// Writes <paramref name="language"/> into the prefix, keeping every other value of the blob intact.
    /// </summary>
    /// <returns>False for a game that does not keep this setting in the registry.</returns>
    public static bool Set(WineRegistryFile file, GameBiz biz, VoiceLanguage language)
    {
        ArgumentNullException.ThrowIfNull(file);
        string key = KeyPath(biz);
        int lang = (int)language;

        if (biz.Game is GameBiz.hk4e)
        {
            JsonNode node;
            byte[]? existing = file.GetBinary(key, GenshinGeneralData);
            string json = existing is null ? string.Empty : Encoding.UTF8.GetString(existing).TrimEnd('\0');
            if (json.Length > 0)
            {
                try
                {
                    node = JsonNode.Parse(json) ?? new JsonObject();
                }
                catch (System.Text.Json.JsonException)
                {
                    // A blob we cannot parse would be destroyed by a rewrite; start from a fresh object instead,
                    // which loses the other keys but leaves a value the game can read.
                    node = new JsonObject();
                }
            }
            else
            {
                node = new JsonObject();
            }

            if (node is not JsonObject)
            {
                node = new JsonObject();
            }
            node["deviceVoiceLanguageType"] = lang;

            // The games read these blobs as NUL-terminated UTF-8, so the terminator is part of the value.
            byte[] payload = [.. Encoding.UTF8.GetBytes(node.ToJsonString()), 0];
            file.SetBinary(key, GenshinGeneralData, payload);
            return true;
        }

        if (biz.Game is GameBiz.hkrpg)
        {
            string text = language switch
            {
                VoiceLanguage.Chinese => "cn",
                VoiceLanguage.English => "en",
                VoiceLanguage.Japanese => "jp",
                VoiceLanguage.Korean => "kr",
                _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
            };
            file.SetBinary(key, StarRailAudioLanguage, [.. Encoding.UTF8.GetBytes(text), 0]);
            return true;
        }

        return false;
    }


    /// <summary>Display name for the UI.</summary>
    public static string DisplayName(VoiceLanguage language) => language switch
    {
        VoiceLanguage.Chinese => "中文",
        VoiceLanguage.English => "英语",
        VoiceLanguage.Japanese => "日语",
        VoiceLanguage.Korean => "韩语",
        _ => language.ToString(),
    };
}
