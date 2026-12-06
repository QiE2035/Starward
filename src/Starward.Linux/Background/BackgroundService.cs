using System.Security.Cryptography;
using Starward.Linux.Data;

namespace Starward.Linux.Background;

/// <summary>An imported background picture.</summary>
public sealed record BackgroundImage(string Path, string Name, long Bytes)
{
    public bool IsCurrent { get; init; }
}

/// <summary>
/// Manages the launcher background pictures the user brought along.
/// </summary>
/// <remarks>
/// <para>
/// Pictures are copied into <c>$XDG_DATA_HOME/Starward/backgrounds</c> under a content hash, so the
/// same file imported twice is stored once and the original can be moved or deleted afterwards. The
/// selected picture is remembered by file name in the shared key-value table.
/// </para>
/// <para>
/// Video backgrounds are not supported: playing one needs a decoder and a compositing surface, and
/// the Linux media stack here is a WebKit page plus Skia. Stills are the supported form; a video can
/// be turned into one frame externally. The upstream feature also offers blur and a slideshow, which
/// are handled by the Skia side.
/// </para>
/// </remarks>
public sealed class BackgroundService
{
    private const string CurrentKey = "Background.Current";

    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif" };

    private readonly string _root;

    public BackgroundService(string? root = null)
    {
        _root = root ?? DefaultRoot();
    }

    /// <summary>The folder pictures are stored in, created on demand.</summary>
    public string Root => Directory.CreateDirectory(_root).FullName;

    public static string DefaultRoot()
    {
        var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (string.IsNullOrWhiteSpace(data))
        {
            data = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? ".", ".local", "share");
        }

        return Path.Combine(data, "Starward", "backgrounds");
    }

    /// <summary>Import a picture. Throws <see cref="NotSupportedException"/> for video or unknown types.</summary>
    public BackgroundImage Import(string source)
    {
        if (!File.Exists(source))
        {
            throw new FileNotFoundException("背景图片不存在", source);
        }

        var extension = Path.GetExtension(source);
        if (!SupportedExtensions.Contains(extension))
        {
            throw new NotSupportedException(
                $"不支持 {extension}：背景只接受图片（{string.Join('、', SupportedExtensions)}）。");
        }

        byte[] content = File.ReadAllBytes(source);
        string hash = Convert.ToHexStringLower(SHA256.HashData(content))[..16];
        string target = Path.Combine(Root, hash + extension.ToLowerInvariant());

        if (!File.Exists(target))
        {
            File.WriteAllBytes(target, content);
        }

        var name = Path.GetFileName(source);
        return new BackgroundImage(target, name, content.LongLength);
    }

    /// <summary>Every stored picture, newest first.</summary>
    public IReadOnlyList<BackgroundImage> List()
    {
        if (!Directory.Exists(_root))
        {
            return [];
        }

        string? current = Current;
        return new DirectoryInfo(_root)
            .EnumerateFiles()
            .Where(file => SupportedExtensions.Contains(file.Extension))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Select(file => new BackgroundImage(file.FullName, file.Name, file.Length)
            {
                IsCurrent = string.Equals(file.FullName, current, StringComparison.Ordinal),
            })
            .ToList();
    }

    /// <summary>The selected picture, or null when the background is off.</summary>
    public string? Current
    {
        get
        {
            var stored = StarwardDatabase.GetValue(CurrentKey, "");
            if (string.IsNullOrWhiteSpace(stored))
            {
                return null;
            }

            var path = Path.Combine(Root, stored);
            return File.Exists(path) ? path : null;
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                StarwardDatabase.DeleteValue(CurrentKey);
                return;
            }

            StarwardDatabase.SetValue(CurrentKey, Path.GetFileName(value));
        }
    }

    /// <summary>Delete a picture; clearing the selection when it was the current one.</summary>
    public bool Remove(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        if (string.Equals(Current, path, StringComparison.Ordinal))
        {
            Current = null;
        }

        return true;
    }
}
