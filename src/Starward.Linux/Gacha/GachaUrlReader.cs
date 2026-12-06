using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Starward.Core;

namespace Starward.Linux.Gacha;

/// <summary>
/// Finds the wish-history page URL that the in-game browser left in its CEF cache.
/// The engine's cache layout is <c>&lt;DataFolder&gt;/webCaches/&lt;version&gt;/Cache/Cache_Data/data_2</c>;
/// the URL sits there as plain text, so the newest cache that still holds one wins.
/// </summary>
public static class GachaUrlReader
{
    /// <summary>Per game: the data folder and the marker the URL starts with.</summary>
    private static readonly Dictionary<string, (string Folder, string Marker)> Layouts = new()
    {
        ["hk4e_cn"] = ("YuanShen_Data", "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha"),
        ["hk4e_bilibili"] = ("YuanShen_Data", "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha"),
        ["hk4e_global"] = ("GenshinImpact_Data", "https://gs.hoyoverse.com/genshin/event/e20190909gacha"),
        ["hkrpg_cn"] = ("StarRail_Data", "https://webstatic.mihoyo.com/hkrpg/event/e20211215gacha"),
        ["hkrpg_bilibili"] = ("StarRail_Data", "https://webstatic.mihoyo.com/hkrpg/event/e20211215gacha"),
        ["hkrpg_global"] = ("StarRail_Data", "https://gs.hoyoverse.com/hkrpg/event/e20211215gacha"),
        ["nap_cn"] = ("ZenlessZoneZero_Data", "https://webstatic.mihoyo.com/nap/event/e20230424gacha"),
        ["nap_bilibili"] = ("ZenlessZoneZero_Data", "https://webstatic.mihoyo.com/nap/event/e20230424gacha"),
        ["nap_global"] = ("ZenlessZoneZero_Data", "https://gs.hoyoverse.com/nap/event/e20230424gacha"),
    };


    /// <summary>True when this game keeps a wish-history page cache at all.</summary>
    public static bool Supports(GameBiz gameBiz) => Layouts.ContainsKey(gameBiz.Value);


    /// <summary>The newest <c>data_2</c> under the install directory, or null when the game never opened that page.</summary>
    public static string? FindCacheFile(GameBiz gameBiz, string installDirectory)
    {
        if (!Layouts.TryGetValue(gameBiz.Value, out (string Folder, string Marker) layout))
        {
            return null;
        }

        string webCaches = Path.Join(installDirectory, layout.Folder, "webCaches");
        if (!Directory.Exists(webCaches))
        {
            return null;
        }

        var candidates = new List<string>();
        string flat = Path.Join(webCaches, "Cache", "Cache_Data", "data_2");
        if (File.Exists(flat))
        {
            candidates.Add(flat);
        }
        foreach (string versionDirectory in Directory.EnumerateDirectories(webCaches))
        {
            string nested = Path.Join(versionDirectory, "Cache", "Cache_Data", "data_2");
            if (File.Exists(nested))
            {
                candidates.Add(nested);
            }
        }

        return candidates
            .Select(path => (Path: path, Written: File.GetLastWriteTimeUtc(path)))
            .OrderByDescending(x => x.Written)
            .Select(x => x.Path)
            .FirstOrDefault();
    }


    /// <summary>The most recent wish-history URL stored under the install directory, or null.</summary>
    public static string? Read(GameBiz gameBiz, string installDirectory)
    {
        string? file = FindCacheFile(gameBiz, installDirectory);
        if (file is null || !Layouts.TryGetValue(gameBiz.Value, out (string Folder, string Marker) layout))
        {
            return null;
        }

        // The cache is written by another process: share it instead of copying, and take the tail.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return TryFind(memory.GetBuffer().AsSpan(0, (int)memory.Length), Encoding.UTF8.GetBytes(layout.Marker));
    }


    /// <summary>Last occurrence of <paramref name="marker"/> up to the next NUL or quote.</summary>
    public static string? TryFind(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> marker)
    {
        int index = buffer.LastIndexOf(marker);
        if (index < 0)
        {
            return null;
        }

        ReadOnlySpan<byte> rest = buffer[index..];
        int end = rest.IndexOfAny((byte)0, (byte)'"');
        if (end <= 0)
        {
            return null;
        }
        return Encoding.UTF8.GetString(rest[..end]);
    }
}
