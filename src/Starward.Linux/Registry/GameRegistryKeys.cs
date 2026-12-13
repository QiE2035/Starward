// Game registry keys and the prefix that owns each of them.
//
// Responsible for: answering "which Wine prefix stores this HKCU key", and for telling a game key
//                  apart from an application key so an unmapped one is refused instead of being
//                  written into the application's own hive.
// Not responsible for: reading or writing registry files (LinuxRegistry), the prefix layout
//                      (WinePrefixLayout), or creating prefixes (Proton does that).
// Update when: a game is added to Starward.Core/GameRegistry, or a client moves its key.

using System;
using System.Collections.Generic;

namespace Starward.Linux.Registry;

/// <summary>
/// The registry subkey of every game client Starward knows, mapped to the prefix folder that holds
/// it. Keys are compared case-insensitively, as Windows does.
/// </summary>
/// <remarks>
/// The two game roots below are complete: an unknown key under one of them is a bug in this map, not
/// a reason to fall back to the application hive, because the game would then read defaults and
/// silently ignore whatever the settings page saved.
/// </remarks>
public static class GameRegistryKeys
{
    /// <summary>
    /// One entry per client. International clients are separate keys from the Chinese ones, and the
    /// prefix folder is the game id, so a global install never shares a prefix with a Chinese one.
    /// </summary>
    private static readonly (string Key, string Folder)[] Map =
    [
        // 中国服
        (@"Software\miHoYo\原神", "hk4e_cn"),
        (@"Software\miHoYo\崩坏：星穹铁道", "hkrpg_cn"),
        (@"Software\miHoYo\绝区零", "nap_cn"),
        (@"Software\miHoYo\崩坏3", "bh3_cn"),
        (@"Software\miHoYo\云·原神", "hk4e_cloud"),

        // 国际服
        (@"Software\miHoYo\Genshin Impact", "hk4e_global"),
        (@"Software\Cognosphere\Star Rail", "hkrpg_global"),
        (@"Software\miHoYo\ZenlessZoneZero", "nap_global"),
        (@"Software\miHoYo\Honkai Impact 3rd", "bh3_global"),
        (@"Software\miHoYo\Honkai Impact 3", "bh3_overseas"),

        // 国际服（繁体/韩文客户端和日服共用同一个注册表键，见 bh3_tw / bh3_jp）
        (@"Software\miHoYo\崩壊3rd", "bh3_tw"),
        (@"Software\miHoYo\붕괴3rd", "bh3_kr"),

        // HYP 启动器（新版米哈游启动器）自己的安装信息
        (@"Software\miHoYo\HYP\1_1", "hyp_cn"),
        (@"Software\Cognosphere\HYP\1_0", "hyp_global"),
    ];

    /// <summary>Roots whose keys belong to a game client; anything below them must be in <see cref="Map"/>.</summary>
    private static readonly string[] GameRoots =
    [
        @"Software\miHoYo\",
        @"Software\Cognosphere\",
    ];

    /// <summary>The mapped keys, longest first, so the most specific key wins.</summary>
    private static readonly (string Key, string Folder)[] ByLength = SortByLength(Map);


    /// <summary>The prefix folder that stores <paramref name="relativeKey"/>, if any.</summary>
    public static bool TryGetPrefixFolder(string relativeKey, out string folder)
    {
        foreach (var (key, candidate) in ByLength)
        {
            if (IsSameOrChild(relativeKey, key))
            {
                folder = candidate;
                return true;
            }
        }
        folder = "";
        return false;
    }


    /// <summary>Whether the key belongs to a game client, whether or not it is mapped.</summary>
    public static bool IsGameKey(string relativeKey)
    {
        foreach (var root in GameRoots)
        {
            if (relativeKey.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }


    /// <summary>Every mapped key, for the message of <see cref="RegistryKeyNotMappedException"/>.</summary>
    public static IReadOnlyList<string> MappedKeys
    {
        get
        {
            var keys = new string[Map.Length];
            for (int i = 0; i < Map.Length; i++)
            {
                keys[i] = Map[i].Key;
            }
            return keys;
        }
    }


    private static bool IsSameOrChild(string key, string candidate)
    {
        if (key.Equals(candidate, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return key.Length > candidate.Length
            && key[candidate.Length] == '\\'
            && key.StartsWith(candidate, StringComparison.OrdinalIgnoreCase);
    }


    private static (string Key, string Folder)[] SortByLength((string Key, string Folder)[] map)
    {
        var copy = (ValueTuple<string, string>[])map.Clone();
        Array.Sort(copy, (x, y) => y.Item1.Length.CompareTo(x.Item1.Length));
        return copy;
    }
}
