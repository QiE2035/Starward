using System.Net.Http;
using System.Net.Http.Headers;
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
        Exception? lastError = null;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    string detail = TryReadMessage(body) ?? ((int)response.StatusCode).ToString();
                    var error = new InvalidOperationException($"获取 {repository} 最新发布失败：{detail}");
                    int code = (int)response.StatusCode;
                    if ((code is 403 or 429 || code >= 500) && attempt < 2)
                    {
                        lastError = error;
                        Logger.Warn($"GitHub release API {repository} returned {code}; retrying ({attempt + 1}/3).");
                        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
                        continue;
                    }
                    throw error;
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
            catch (Exception ex) when ((ex is HttpRequestException or IOException or TaskCanceledException)
                && !cancellationToken.IsCancellationRequested && attempt < 2)
            {
                lastError = ex;
                Logger.Warn($"GitHub release API {repository} failed; retrying ({attempt + 1}/3): {ex.Message}");
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            }
        }
        throw lastError ?? new InvalidOperationException($"获取 {repository} 最新发布失败。");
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
        Exception? lastError = null;
        try
        {
            // Large Proton archives can lose the TLS connection several times on a flaky link;
            // resume from the bytes already on disk instead of restarting the whole download.
            for (int attempt = 0; attempt < 600; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                long existing = File.Exists(file) ? new FileInfo(file).Length : 0;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
                    if (existing > 0)
                    {
                        request.Headers.Range = new RangeHeaderValue(existing, null);
                    }
                    using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                        .ConfigureAwait(false);
                    bool resume = existing > 0 && response.StatusCode == System.Net.HttpStatusCode.PartialContent;
                    response.EnsureSuccessStatusCode();
                    if (!resume)
                    {
                        existing = 0;
                    }
                    long total = response.Content.Headers.ContentRange?.Length
                        ?? (response.Content.Headers.ContentLength is long length ? existing + length : -1);
                    await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                    await using var target = new FileStream(
                        file,
                        resume ? FileMode.Append : FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        useAsync: true);
                    byte[] buffer = new byte[81920];
                    long done = existing;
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
                    await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                    progress?.Report(1);
                    return new DownloadedRelease(asset, file);
                }
                catch (Exception ex) when ((ex is HttpRequestException or IOException or TaskCanceledException)
                    && !cancellationToken.IsCancellationRequested && attempt < 599)
                {
                    lastError = ex;
                    if (attempt == 0 || (attempt + 1) % 10 == 0)
                    {
                        Logger.Warn($"Download of {asset.Name} interrupted at {existing} bytes; retrying ({attempt + 1}/600): {ex.Message}");
                    }
                    await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
                }
            }
            throw lastError ?? new IOException($"下载 {asset.Name} 失败。");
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
