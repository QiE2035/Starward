using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Starward.Linux.Runtime;

public sealed record ReleaseAsset(string Tag, string Name, string DownloadUrl);

public sealed record DownloadedRelease(ReleaseAsset Asset, string FilePath);

/// <summary>
/// Downloads the latest GitHub release asset for a repository. Anonymous GitHub API calls are
/// rate-limited; failures surface as readable messages rather than silent empty downloads.
/// </summary>
public sealed class ReleaseDownloader
{
    private static readonly Regex RepositoryPattern = new(@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$", RegexOptions.Compiled);
    private readonly HttpClient _http;

    public ReleaseDownloader(HttpClient? http = null)
    {
        _http = http ?? CreateClient();
    }

    public static bool IsValidRepository(string? repository) =>
        !string.IsNullOrWhiteSpace(repository) && RepositoryPattern.IsMatch(repository.Trim());

    public async Task<ReleaseAsset> GetLatestAssetAsync(
        string repository,
        Func<string, bool> assetFilter,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidRepository(repository))
        {
            throw new ArgumentException("GitHub 仓库格式应为 owner/repo。", nameof(repository));
        }
        string url = $"https://api.github.com/repos/{repository.Trim()}/releases/latest";
        using var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string detail = TryReadMessage(body) ?? ((int)response.StatusCode).ToString();
            throw new InvalidOperationException($"获取 {repository} 最新发布失败：{detail}");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        string tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? "" : "";
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? "" : "";
                string download = asset.TryGetProperty("browser_download_url", out var urlElement) ? urlElement.GetString() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(download) && assetFilter(name))
                {
                    return new ReleaseAsset(tag, name, download);
                }
            }
        }
        throw new InvalidOperationException($"{repository} 的最新发布中没有可用的下载文件。");
    }

    public async Task<DownloadedRelease> DownloadLatestAsync(
        string repository,
        Func<string, bool> assetFilter,
        string downloadDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var asset = await GetLatestAssetAsync(repository, assetFilter, cancellationToken).ConfigureAwait(false);
        Directory.CreateDirectory(downloadDirectory);
        string file = Path.Combine(downloadDirectory, Guid.NewGuid().ToString("N") + "-" + SanitizeFileName(asset.Name));
        try
        {
            using var response = await _http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            long total = response.Content.Headers.ContentLength ?? -1;
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var target = File.Create(file);
            byte[] buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                done += read;
                if (total > 0)
                {
                    progress?.Report(Math.Clamp((double)done / total, 0, 1));
                }
            }
            progress?.Report(1);
            return new DownloadedRelease(asset, file);
        }
        catch
        {
            try { File.Delete(file); } catch { }
            throw;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Starward-Linux/0.1");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static string? TryReadMessage(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("message", out var message) ? message.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var chars = name.Select(static ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_').ToArray();
        return new string(chars);
    }
}
