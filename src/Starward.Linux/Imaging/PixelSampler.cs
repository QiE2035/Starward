using SkiaSharp;

namespace Starward.Linux.Imaging;

/// <summary>
/// Decodes a picture into BGRA bytes so callers can pick a theme colour out of it.
/// </summary>
/// <remarks>
/// Responsible for: turning a local file into a small BGRA buffer plus its size.
/// Not responsible for: measuring (see <see cref="Thumbnailer.Measure"/>) or showing the image in XAML.
/// Update when: another feature needs pixel access and the sample size has to change.
/// </remarks>
public static class PixelSampler
{
    /// <summary>Pictures are scaled down before sampling; the accent colour does not need full resolution.</summary>
    public const int MaxSampleEdge = 256;

    public static bool TryReadBgra(string path, out byte[] bgra, out int width, out int height)
    {
        bgra = [];
        width = 0;
        height = 0;
        try
        {
            using var stream = File.OpenRead(path);
            return TryReadBgra(stream, out bgra, out width, out height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool TryReadBgra(Stream source, out byte[] bgra, out int width, out int height)
    {
        bgra = [];
        width = 0;
        height = 0;
        try
        {
            using var data = ReadAll(source);
            // 不要给 Decode 传 0x0 的 SKImageInfo：Skia 会把它当成目标尺寸，宽高为零时直接返回 null。
            // 先按文件自身格式解码，色彩类型在 Normalize 里统一成 BGRA。
            using var bitmap = SKBitmap.Decode(data);
            if (bitmap is null)
            {
                return false;
            }
            using var scaled = Scale(bitmap);
            using var normalized = Normalize(scaled);
            width = normalized.Width;
            height = normalized.Height;
            bgra = normalized.Bytes;
            return bgra.Length == width * height * 4;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static SKBitmap Scale(SKBitmap bitmap)
    {
        int edge = Math.Max(bitmap.Width, bitmap.Height);
        if (edge <= MaxSampleEdge)
        {
            return bitmap.Copy();
        }
        float factor = (float)MaxSampleEdge / edge;
        var info = new SKImageInfo(
            Math.Max(1, (int)(bitmap.Width * factor)),
            Math.Max(1, (int)(bitmap.Height * factor)),
            SKColorType.Bgra8888,
            SKAlphaType.Premul);
        var scaled = new SKBitmap(info);
        using var image = SKImage.FromBitmap(bitmap);
        using var surface = SKSurface.Create(info);
        surface.Canvas.DrawImage(image, SKRect.Create(info.Width, info.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        surface.Canvas.Flush();
        surface.ReadPixels(info, scaled.GetPixels(), info.RowBytes, 0, 0);
        return scaled;
    }

    /// <summary>Every pixel counts toward the colour statistics, so opaque alpha keeps the maths simple.</summary>
    private static SKBitmap Normalize(SKBitmap bitmap)
    {
        if (bitmap.Info.ColorType == SKColorType.Bgra8888 && bitmap.AlphaType == SKAlphaType.Opaque)
        {
            return bitmap.Copy();
        }
        var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Black);
        canvas.DrawBitmap(bitmap, 0, 0);
        canvas.Flush();
        return result;
    }

    /// <summary>Skia crashes when reading past the end of a managed stream, so hand it a copy.</summary>
    private static SKData ReadAll(Stream source)
    {
        if (source.CanSeek)
        {
            source.Position = 0;
        }
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SKData.CreateCopy(buffer.ToArray());
    }
}
