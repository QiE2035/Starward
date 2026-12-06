using SkiaSharp;

namespace Starward.Linux.Imaging;

/// <summary>Output container for images produced on the fly.</summary>
public enum ThumbnailFormat
{
    Png,
    Jpeg,
}

/// <summary>
/// Decoding, resizing and cropping, backed by SkiaSharp.
/// </summary>
/// <remarks>
/// Replaces <c>Starward.Codec</c>, which targets <c>net10.0-windows7.0</c> and reaches for
/// <c>BitmapDecoder</c>, <c>CanvasDevice</c> and WinRT surfaces. Thumbnails generated here feed the
/// game-account and screenshot lists; gamut/gain-map work is a separate concern.
/// </remarks>
public static class Thumbnailer
{
    /// <summary>Largest edge to keep, 0 or less means "keep the original size".</summary>
    public const int DefaultMaxEdge = 320;

    /// <summary>
    /// Scale the image so its longer edge is at most <paramref name="maxEdge"/>, never enlarging.
    /// Returns null when the bytes are not a decodable image.
    /// </summary>
    public static byte[]? Create(
        Stream source,
        int maxEdge = DefaultMaxEdge,
        ThumbnailFormat format = ThumbnailFormat.Png,
        int quality = 82)
    {
        using var bitmap = Decode(source);
        if (bitmap is null)
        {
            return null;
        }

        var longest = Math.Max(bitmap.Width, bitmap.Height);
        if (maxEdge <= 0 || longest <= maxEdge)
        {
            return Encode(bitmap, format, quality);
        }

        var scale = (float)maxEdge / longest;
        var width = Math.Max(1, (int)MathF.Round(bitmap.Width * scale));
        var height = Math.Max(1, (int)MathF.Round(bitmap.Height * scale));

        using var scaled = bitmap.Resize(new SKImageInfo(width, height, bitmap.ColorType, bitmap.AlphaType), SKSamplingOptions.Default);
        return scaled is null ? null : Encode(scaled, format, quality);
    }

    /// <summary>
    /// Cut <paramref name="region"/> out of the image. The region is clamped to the image bounds,
    /// so callers can hand over values from a zoomed control without pre-checking.
    /// </summary>
    public static byte[]? Crop(
        Stream source,
        SKRectI region,
        ThumbnailFormat format = ThumbnailFormat.Png,
        int quality = 82)
    {
        using var bitmap = Decode(source);
        if (bitmap is null)
        {
            return null;
        }

        var bounds = new SKRectI(0, 0, bitmap.Width, bitmap.Height);
        var safe = SKRectI.Intersect(region, bounds);
        if (safe.Width <= 0 || safe.Height <= 0)
        {
            return null;
        }

        var info = new SKImageInfo(safe.Width, safe.Height, bitmap.ColorType, bitmap.AlphaType);
        using var cropped = new SKBitmap(info);
        using (var canvas = new SKCanvas(cropped))
        {
            canvas.DrawBitmap(bitmap, safe, new SKRect(0, 0, safe.Width, safe.Height));
        }

        return Encode(cropped, format, quality);
    }

    /// <summary>Read pixel dimensions without keeping the decoded pixels around.</summary>
    public static SKSizeI? Measure(Stream source)
    {
        using var data = ReadAll(source);
        using var codec = SKCodec.Create(data);
        return codec is null ? null : new SKSizeI(codec.Info.Width, codec.Info.Height);
    }

    private static SKBitmap? Decode(Stream source)
    {
        using var data = ReadAll(source);
        return SKBitmap.Decode(data);
    }

    /// <summary>
    /// Skia's managed-stream adapters peek past the end of a <see cref="MemoryStream"/> and crash
    /// the process (measured), so callers hand over bytes and Skia wraps them in an SKData.
    /// </summary>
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

    private static byte[]? Encode(SKBitmap bitmap, ThumbnailFormat format, int quality)
    {
        var (skFormat, skQuality) = format == ThumbnailFormat.Jpeg
            ? (SKEncodedImageFormat.Jpeg, Math.Clamp(quality, 1, 100))
            : (SKEncodedImageFormat.Png, 100);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(skFormat, skQuality);
        return data?.ToArray();
    }
}
