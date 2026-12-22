using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Starward.Linux.Runtime;

/// <summary>
/// Installs a Proton archive (for example GE-Proton) under <c>&lt;data&gt;/runtimes</c>.
/// The archive is validated to contain <c>proton</c> and <c>files/</c> before moving into place.
/// </summary>
public sealed class RunnerInstaller
{
    private static readonly Regex FolderPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._+-]*$", RegexOptions.Compiled);
    private readonly string _runtimesRoot;
    private readonly ReleaseDownloader _releases;

    public RunnerInstaller(string runtimesRoot, ReleaseDownloader? releases = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimesRoot);
        _runtimesRoot = Path.GetFullPath(runtimesRoot);
        _releases = releases ?? new ReleaseDownloader();
    }

    public async Task<ComponentOperationResult> InstallLatestAsync(
        string repository,
        IProgress<string>? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!ReleaseDownloader.IsValidRepository(repository))
        {
            return new ComponentOperationResult(false, "运行时源格式应为 GitHub 的 owner/repo。");
        }
        try
        {
            status?.Report("正在查询 Proton 最新发布…");
            string downloadDirectory = Path.Combine(Path.GetDirectoryName(_runtimesRoot)!, ".runtime-downloads");
            var downloaded = await _releases.DownloadLatestAsync(
                repository,
                IsCompatibleArchive,
                downloadDirectory,
                progress: null,
                cancellationToken).ConfigureAwait(false);
            try
            {
                status?.Report($"正在解压 {downloaded.Asset.Name}…");
                string folder = RemoveArchiveSuffix(downloaded.Asset.Name);
                return InstallArchive(downloaded.FilePath, folder);
            }
            finally
            {
                try { File.Delete(downloaded.FilePath); } catch { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or InvalidDataException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            return new ComponentOperationResult(false, $"安装运行时失败：{ex.Message}");
        }
    }

    public ComponentOperationResult InstallArchive(string archivePath, string? folderName = null)
    {
        folderName = (folderName ?? RemoveArchiveSuffix(Path.GetFileName(archivePath))).Trim();
        if (!FolderPattern.IsMatch(folderName))
        {
            return new ComponentOperationResult(false, "运行时目录名不合法。");
        }
        string staging = Path.Combine(_runtimesRoot, ".staging-" + Guid.NewGuid().ToString("N"));
        try
        {
            ArchiveExtractor.Extract(archivePath, staging);
            string? payload = FindProtonRoot(staging);
            if (payload is null)
            {
                return new ComponentOperationResult(false, "归档中没有找到 Proton 布局（proton + files/）。");
            }
            Directory.CreateDirectory(_runtimesRoot);
            string final = Path.Combine(_runtimesRoot, folderName);
            if (Directory.Exists(final))
            {
                return new ComponentOperationResult(false, $"运行时目录已存在：{folderName}");
            }
            Directory.Move(payload, final);
            return new ComponentOperationResult(true, $"已安装运行时 {folderName}。", folderName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            return new ComponentOperationResult(false, $"安装运行时失败：{ex.Message}");
        }
        finally
        {
            try
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static bool IsProtonRoot(string directory) =>
        File.Exists(Path.Combine(directory, "proton")) && Directory.Exists(Path.Combine(directory, "files"));

    /// <summary>
    /// Proton releases ship one archive per CPU architecture. GitHub returns assets in the
    /// release's upload order, so a filter that only checks the name prefix would install an
    /// aarch64 archive on x86_64 when it happens to be listed first.
    /// </summary>
    internal static bool IsCompatibleArchive(string name)
    {
        bool isProtonArchive = (name.StartsWith("GE-Proton", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase))
            && (name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".tar.zst", StringComparison.OrdinalIgnoreCase));
        if (!isProtonArchive)
        {
            return false;
        }

        string lower = name.ToLowerInvariant();
        bool isArm = lower.Contains("aarch64") || lower.Contains("arm64") || lower.Contains("armv");
        bool isX64 = lower.Contains("x86_64") || lower.Contains("x64") || lower.Contains("amd64");
        return RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => !isArm,
            Architecture.Arm64 => !isX64,
            _ => true,
        };
    }

    private static string? FindProtonRoot(string staging)
    {
        if (IsProtonRoot(staging))
        {
            return staging;
        }
        foreach (var child in Directory.EnumerateDirectories(staging))
        {
            if (IsProtonRoot(child))
            {
                return child;
            }
            foreach (var grandchild in Directory.EnumerateDirectories(child))
            {
                if (IsProtonRoot(grandchild))
                {
                    return grandchild;
                }
            }
        }
        return null;
    }

    private static string RemoveArchiveSuffix(string name)
    {
        foreach (var suffix in new[] { ".tar.gz", ".tar.xz", ".tar.zst", ".tgz", ".txz" })
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return name[..^suffix.Length];
            }
        }
        return name;
    }
}
