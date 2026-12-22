using Starward.Linux.Settings;
using System.Text.RegularExpressions;

namespace Starward.Linux.Runtime;

public enum ComponentKind
{
    Dxvk,
    Vkd3d,
}

/// <summary>Result of installing, selecting or removing a component or runner.</summary>
public sealed record ComponentOperationResult(bool Success, string Message, string? Version = null);

/// <summary>
/// 负责：DXVK/VKD3D 组件的本地清单、下载安装、版本选择、删除，以及启动前向 Wine/Umu 前缀注入 DLL。
/// 不负责：Proton 自带组件（dwproton 由 Proton 自己管理）、运行环境页布局或下载源 UI。
/// 何时更新：组件归档布局、注入策略或活跃版本设置变化时。
/// </summary>
public sealed class ComponentManager
{
    private static readonly Regex VersionPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._+-]*$", RegexOptions.Compiled);
    private readonly string _dataDirectory;
    private readonly string _componentsRoot;
    private readonly AppSettings _settings;
    private readonly ReleaseDownloader _releases;

    public ComponentManager(string dataDirectory, AppSettings? settings = null, ReleaseDownloader? releases = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _dataDirectory = Path.GetFullPath(dataDirectory);
        _componentsRoot = Path.Combine(_dataDirectory, "components");
        _settings = settings ?? new AppSettings();
        _releases = releases ?? new ReleaseDownloader();
    }

    public string ComponentsRoot => _componentsRoot;

    public string Source(ComponentKind kind) =>
        kind == ComponentKind.Dxvk ? _settings.DxvkSource : _settings.Vkd3dSource;

    public bool SetSource(ComponentKind kind, string? source)
    {
        string normalized = source?.Trim() ?? string.Empty;
        if (!ReleaseDownloader.IsValidRepository(normalized))
        {
            return false;
        }
        if (kind == ComponentKind.Dxvk)
        {
            _settings.DxvkSource = normalized;
        }
        else
        {
            _settings.Vkd3dSource = normalized;
        }
        return true;
    }

    public IReadOnlyList<string> Installed(ComponentKind kind)
    {
        string root = KindRoot(kind);
        if (!Directory.Exists(root))
        {
            return [];
        }
        try
        {
            return Directory.EnumerateDirectories(root)
                .Where(directory => VersionPattern.IsMatch(Path.GetFileName(directory)) && HasPayload(directory))
                .Select(Path.GetFileName)
                .Where(static x => !string.IsNullOrEmpty(x))
                .Select(static x => x!)
                .OrderByDescending(static x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public string? ActiveVersion(ComponentKind kind)
    {
        string? version = kind == ComponentKind.Dxvk ? _settings.DxvkVersion : _settings.Vkd3dVersion;
        return !string.IsNullOrWhiteSpace(version) && Installed(kind).Contains(version, StringComparer.Ordinal)
            ? version
            : null;
    }

    public ComponentOperationResult SetActive(ComponentKind kind, string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            if (kind == ComponentKind.Dxvk)
            {
                _settings.DxvkVersion = null;
            }
            else
            {
                _settings.Vkd3dVersion = null;
            }
            return new ComponentOperationResult(true, "已停用该组件。");
        }
        version = version.Trim();
        if (!VersionPattern.IsMatch(version) || !Installed(kind).Contains(version, StringComparer.Ordinal))
        {
            return new ComponentOperationResult(false, $"未找到组件版本：{version}");
        }
        if (kind == ComponentKind.Dxvk)
        {
            _settings.DxvkVersion = version;
        }
        else
        {
            _settings.Vkd3dVersion = version;
        }
        return new ComponentOperationResult(true, $"已启用 {DisplayName(kind)} {version}。", version);
    }

    public ComponentOperationResult Remove(ComponentKind kind, string version)
    {
        if (string.IsNullOrWhiteSpace(version) || !VersionPattern.IsMatch(version))
        {
            return new ComponentOperationResult(false, "组件版本不合法。");
        }
        string directory = Path.Combine(KindRoot(kind), version);
        if (!Directory.Exists(directory))
        {
            return new ComponentOperationResult(false, $"未找到组件版本：{version}");
        }
        try
        {
            Directory.Delete(directory, recursive: true);
            string? active = kind == ComponentKind.Dxvk ? _settings.DxvkVersion : _settings.Vkd3dVersion;
            if (string.Equals(active, version, StringComparison.Ordinal))
            {
                SetActive(kind, null);
            }
            return new ComponentOperationResult(true, $"已删除 {DisplayName(kind)} {version}。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ComponentOperationResult(false, $"删除组件失败：{ex.Message}");
        }
    }

    public async Task<ComponentOperationResult> InstallLatestAsync(
        ComponentKind kind,
        IProgress<string>? status = null,
        CancellationToken cancellationToken = default)
    {
        string source = Source(kind);
        if (!ReleaseDownloader.IsValidRepository(source))
        {
            return new ComponentOperationResult(false, "组件源格式应为 GitHub 的 owner/repo。");
        }
        try
        {
            status?.Report($"正在查询 {DisplayName(kind)} 最新发布…");
            string suffix = kind == ComponentKind.Dxvk ? ".tar.gz" : ".tar.zst";
            string prefix = kind == ComponentKind.Dxvk ? "dxvk-" : "vkd3d-proton-";
            string downloadDirectory = Path.Combine(_dataDirectory, "components", ".downloads");
            var downloaded = await _releases.DownloadLatestAsync(
                source,
                name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase),
                downloadDirectory,
                progress: null,
                cancellationToken).ConfigureAwait(false);
            try
            {
                status?.Report($"正在解压 {downloaded.Asset.Name}…");
                string version = NormalizeVersion(downloaded.Asset.Tag, downloaded.Asset.Name, prefix);
                var result = InstallArchive(kind, version, downloaded.FilePath);
                if (result.Success)
                {
                    SetActive(kind, version);
                }
                return result;
            }
            finally
            {
                try { File.Delete(downloaded.FilePath); } catch { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or InvalidDataException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            return new ComponentOperationResult(false, $"安装组件失败：{ex.Message}");
        }
    }

    /// <summary>Install a downloaded archive into <c>components/&lt;kind&gt;/&lt;version&gt;</c>.</summary>
    public ComponentOperationResult InstallArchive(ComponentKind kind, string version, string archivePath)
    {
        version = version.Trim().TrimStart('v', 'V');
        if (!VersionPattern.IsMatch(version))
        {
            return new ComponentOperationResult(false, "组件版本不合法。");
        }
        string staging = Path.Combine(_componentsRoot, ".staging-" + Guid.NewGuid().ToString("N"));
        try
        {
            ArchiveExtractor.Extract(archivePath, staging);
            string? payload = FindPayloadRoot(staging);
            if (payload is null)
            {
                return new ComponentOperationResult(false, "归档中没有找到 x64/x32/x86 DLL 目录。");
            }
            string final = Path.Combine(KindRoot(kind), version);
            if (Directory.Exists(final))
            {
                return new ComponentOperationResult(true, $"{DisplayName(kind)} {version} 已安装。", version);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(final)!);
            Directory.Move(payload, final);
            return new ComponentOperationResult(true, $"已安装 {DisplayName(kind)} {version}。", version);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            return new ComponentOperationResult(false, $"安装组件失败：{ex.Message}");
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

    /// <summary>
    /// Copies selected DLLs into an existing or soon-to-be-created Wine prefix and returns the
    /// <c>WINEDLLOVERRIDES</c> value. Returns null when no component is selected.
    /// </summary>
    public string? ApplyToPrefix(string pfxDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pfxDirectory);
        string[] targets = ["system32", "syswow64"];
        var overrides = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kind in new[] { ComponentKind.Dxvk, ComponentKind.Vkd3d })
        {
            string? version = ActiveVersion(kind);
            if (version is null)
            {
                continue;
            }
            string component = Path.Combine(KindRoot(kind), version);
            foreach (var pair in new[] { ("x64", 0), ("x32", 1), ("x86", 1) })
            {
                string source = Path.Combine(component, pair.Item1);
                if (!Directory.Exists(source))
                {
                    continue;
                }
                string target = Path.Combine(pfxDirectory, "drive_c", "windows", targets[pair.Item2]);
                foreach (var dll in Directory.EnumerateFiles(source, "*.dll", SearchOption.TopDirectoryOnly))
                {
                    Directory.CreateDirectory(target);
                    File.Copy(dll, Path.Combine(target, Path.GetFileName(dll)), overwrite: true);
                    overrides.Add(Path.GetFileNameWithoutExtension(dll));
                }
            }
        }
        return overrides.Count == 0
            ? null
            : string.Join(",", overrides.Select(static x => x + "=n,b"));
    }

    private string KindRoot(ComponentKind kind) =>
        Path.Combine(_componentsRoot, kind == ComponentKind.Dxvk ? "dxvk" : "vkd3d");

    private static bool HasPayload(string directory)
    {
        foreach (var arch in new[] { "x64", "x32", "x86" })
        {
            string path = Path.Combine(directory, arch);
            try
            {
                if (Directory.Exists(path) && Directory.EnumerateFiles(path, "*.dll").Any())
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
        return false;
    }

    private static string? FindPayloadRoot(string staging)
    {
        if (HasPayload(staging))
        {
            return staging;
        }
        foreach (var child in Directory.EnumerateDirectories(staging))
        {
            if (HasPayload(child))
            {
                return child;
            }
        }
        foreach (var child in Directory.EnumerateDirectories(staging))
        {
            foreach (var grandchild in Directory.EnumerateDirectories(child))
            {
                if (HasPayload(grandchild))
                {
                    return grandchild;
                }
            }
        }
        return null;
    }

    private static string NormalizeVersion(string tag, string assetName, string prefix)
    {
        string value = string.IsNullOrWhiteSpace(tag)
            ? Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(assetName))
            : tag.Trim();
        value = value.TrimStart('v', 'V');
        if (!VersionPattern.IsMatch(value))
        {
            value = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(assetName));
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = value[prefix.Length..];
            }
        }
        return value;
    }

    private static string DisplayName(ComponentKind kind) => kind == ComponentKind.Dxvk ? "DXVK" : "VKD3D-Proton";
}
