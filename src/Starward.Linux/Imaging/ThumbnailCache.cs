using Starward.Linux.Imaging;

namespace Starward.Linux.Imaging;

/// <summary>
/// Disk cache for generated thumbnails, keyed by source path, modification time and size.
/// </summary>
/// <remarks>
/// The Windows implementation keyed on a hash of the file bytes rounded through
/// <c>FileProperties</c>; here the stat triple is enough, and touching the file invalidates it.
/// </remarks>
public sealed class ThumbnailCache(string directory)
{
    /// <summary>Directory the thumbnails are written to; created on demand.</summary>
    public string Directory { get; } = directory;

    /// <summary>
    /// Return the cached thumbnail for <paramref name="sourcePath"/>, or generate and store it.
    /// Returns null when the source is missing or not decodable.
    /// </summary>
    public string? GetOrCreate(
        string sourcePath,
        int maxEdge = Thumbnailer.DefaultMaxEdge,
        ThumbnailFormat format = ThumbnailFormat.Png)
    {
        var source = new FileInfo(sourcePath);
        if (!source.Exists)
        {
            return null;
        }

        System.IO.Directory.CreateDirectory(Directory);
        var target = System.IO.Path.Combine(Directory, $"{Key(sourcePath, source, maxEdge, format)}.{Extension(format)}");
        if (File.Exists(target))
        {
            return target;
        }

        byte[]? bytes;
        try
        {
            using var stream = File.OpenRead(sourcePath);
            bytes = Thumbnailer.Create(stream, maxEdge, format);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        if (bytes is null)
        {
            return null;
        }

        // Write through a temporary file so a concurrent reader never sees a half-written thumbnail.
        var temporary = target + ".tmp";
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, target, overwrite: true);
        return target;
    }

    /// <summary>Drop every cached thumbnail for one source, whatever its size or format.</summary>
    public void Invalidate(string sourcePath)
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return;
        }

        var prefix = Hash(sourcePath);
        foreach (var file in System.IO.Directory.EnumerateFiles(Directory, prefix + "-*"))
        {
            File.Delete(file);
        }
    }

    private static string Key(string sourcePath, FileInfo source, int maxEdge, ThumbnailFormat format)
        => $"{Hash(sourcePath)}-{source.LastWriteTimeUtc.Ticks:x}-{source.Length:x}-{maxEdge}-{(int)format}";

    private static string Hash(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToHexStringLower(bytes)[..16];
    }

    private static string Extension(ThumbnailFormat format)
        => format == ThumbnailFormat.Jpeg ? "jpg" : "png";
}
