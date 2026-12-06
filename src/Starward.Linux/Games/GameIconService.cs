using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.Games;

/// <summary>A game's icon as it was cached on disk.</summary>
/// <param name="Path">Local file holding the image.</param>
/// <param name="Bytes">Its size.</param>
/// <param name="Downloaded">True when this call fetched it, false when the cached copy was reused.</param>
public sealed record GameIcon(string Path, long Bytes, bool Downloaded);


/// <summary>
/// Downloads the per-game icons the launcher API reports and caches them on disk.
/// </summary>
/// <remarks>
/// The official client ships no icon files here — the only source is the <c>icon</c> URL of the launcher API,
/// which is why the widget and the game list get their artwork from this cache rather than from the install
/// directory. Files are named after the game and carry the API's md5 in a sidecar so a changed icon is fetched
/// again; a missing network never throws, it just leaves the caller without a path.
/// </remarks>
public sealed class GameIconService
{
    private readonly string _folder;

    private readonly HttpClient _http;

    /// <param name="folder">Directory to keep icons in, normally <c>&lt;data&gt;/icons</c>.</param>
    /// <param name="http">Client to fetch with; a shared one is fine.</param>
    public GameIconService(string folder, HttpClient? http = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        _folder = folder;
        _http = http ?? SharedHttp;
    }


    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(30) };


    /// <summary>The cached path for a game, whether or not the file exists.</summary>
    public string PathFor(GameBiz biz) => Path.Combine(_folder, biz.Value + ".png");


    /// <summary>The cached icon, or null while it has never been downloaded.</summary>
    public GameIcon? Cached(GameBiz biz)
    {
        string path = PathFor(biz);
        return File.Exists(path) ? new GameIcon(path, new FileInfo(path).Length, false) : null;
    }


    /// <summary>
    /// Returns the icon for a game, downloading it when the cache is missing or stale.
    /// </summary>
    /// <param name="info">The game's entry from the launcher API, which carries the URL and md5.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>Null when the API entry has no icon or the download failed.</returns>
    public async Task<GameIcon?> GetAsync(GameInfo info, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(info);
        GameBiz biz = info.GameBiz;
        if (biz.Value is not { Length: > 0 })
        {
            return null;
        }

        string path = PathFor(biz);
        string stampPath = path + ".md5";
        string md5 = info.Display?.Icon?.MD5 ?? string.Empty;

        if (File.Exists(path) && File.Exists(stampPath))
        {
            string cachedMd5 = (await File.ReadAllTextAsync(stampPath, cancellationToken)).Trim();
            if (md5.Length == 0 || string.Equals(cachedMd5, md5, StringComparison.OrdinalIgnoreCase))
            {
                return new GameIcon(path, new FileInfo(path).Length, false);
            }
        }

        if (info.Display?.Icon?.Url is not { Length: > 0 } url)
        {
            return Cached(biz);
        }

        try
        {
            byte[] bytes = await _http.GetByteArrayAsync(url, cancellationToken);
            if (bytes.Length == 0)
            {
                return Cached(biz);
            }

            Directory.CreateDirectory(_folder);
            // Write beside the target and move, so a crash never leaves a half icon that later looks cached.
            string temp = path + ".tmp";
            await File.WriteAllBytesAsync(temp, bytes, cancellationToken);
            File.Move(temp, path, overwrite: true);
            // The API omits the md5 for most icons, so the stamp falls back to the bytes we just wrote; that still
            // lets a later call tell a complete cached file from a stale one.
            string stamp = md5.Length > 0 ? md5 : Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant();
            await File.WriteAllTextAsync(stampPath, stamp, cancellationToken);

            return new GameIcon(path, bytes.LongLength, true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            // A missing icon is cosmetic; the caller falls back to its own placeholder.
            Logger.Warn($"game icon for {biz.Value} is unavailable: {ex.Message}");
            return Cached(biz);
        }
    }


    /// <summary>Fetches the icons of every game the launcher API knows, or as many as the network allows.</summary>
    public async Task<IReadOnlyList<GameIcon>> RefreshAllAsync(HoYoPlayClient client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        var result = new System.Collections.Generic.List<GameIcon>();
        var infos = await client.GetGameInfoAsync(cancellationToken);
        foreach (GameInfo info in infos)
        {
            if (await GetAsync(info, cancellationToken) is { } icon)
            {
                result.Add(icon);
            }
        }

        return result;
    }


    /// <summary>The md5 of a file, for callers that want to compare a cached icon with the API's.</summary>
    public static async Task<string> HashAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(path);
        byte[] hash = await MD5.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
