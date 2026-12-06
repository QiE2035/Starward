using Starward.Linux.Imaging;

namespace Starward.Linux.Capture;

/// <summary>A screenshot the game or the user asked for, already filed away.</summary>
public sealed record CaptureResult(string Path, long Length, string? Thumbnail);

/// <summary>
/// Files a portal capture into the screenshot folder and prepares its thumbnail.
/// </summary>
/// <remarks>
/// The portal writes wherever the user configured, so the file is moved into Starward's own
/// folder to keep the list consistent; a Portals-contract reply of any code other than success
/// means the user cancelled, and nothing is filed.
/// </remarks>
public sealed class ScreenshotService(
    Func<bool, CancellationToken, Task<PortalScreenshot>> capture,
    ThumbnailCache cache,
    string folder)
{
    /// <summary>Folder captures are filed into.</summary>
    public string Folder { get; } = folder;

    /// <summary>
    /// Take a screenshot. Returns null when the portal declined (user cancelled, no permission) or
    /// produced a file that vanished.
    /// </summary>
    public async Task<CaptureResult?> TakeAsync(bool interactive = false, CancellationToken cancellationToken = default)
    {
        var shot = await capture(interactive, cancellationToken).ConfigureAwait(false);
        if (shot.Response != ScreenshotPortal.ResponseSuccess || shot.Path is null || !File.Exists(shot.Path))
        {
            return null;
        }

        Directory.CreateDirectory(Folder);
        var target = System.IO.Path.Combine(Folder, BuildName());
        MoveOrCopy(shot.Path, target);

        var length = new FileInfo(target).Length;
        var thumbnail = cache.GetOrCreate(target);
        return new CaptureResult(target, length, thumbnail);
    }

    /// <summary><c>2026-12-07_01-55-43.png</c>, monotonic enough for a screenshot list.</summary>
    public static string BuildName(DateTime? timestamp = null)
    {
        var now = timestamp ?? DateTime.Now;
        var name = now.ToString("yyyy-MM-dd_HH-mm-ss");
        return $"{name}.png";
    }

    private static void MoveOrCopy(string source, string target)
    {
        // The portal usually lives in another process tree, but same-filesystem moves are the
        // common case; fall back to a copy when the rename crosses devices.
        try
        {
            File.Move(source, target, overwrite: false);
        }
        catch (IOException)
        {
            File.Copy(source, target, overwrite: true);
            try
            {
                File.Delete(source);
            }
            catch (IOException)
            {
                // Leaving the portal's copy behind is harmless.
            }
        }
    }
}
