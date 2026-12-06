using SkiaSharp;

namespace Starward.Linux.Imaging;

/// <summary>
/// Compositing helpers the app chrome needs: cover-fill, blur, tint.
/// </summary>
/// <remarks>
/// The Win2D version blurs at full resolution through a GPU shader. Here the blur is done on a
/// downscaled copy and scaled back up, which costs a fraction of the time for the same visual
/// result — a background stays behind blur, so the lost detail is invisible.
/// </remarks>
public static class ImageEffects
{
    /// <summary>Blur <paramref name="sigma"/> at <paramref name="downscale"/> resolution and back.</summary>
    public static SKBitmap Blur(SKBitmap source, float sigma, int downscale = 4)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (sigma <= 0)
        {
            return Copy(source);
        }

        downscale = Math.Clamp(downscale, 1, 16);
        int width = Math.Max(1, source.Width / downscale);
        int height = Math.Max(1, source.Height / downscale);
        float scaledSigma = Math.Max(0.1f, sigma / downscale);

        using var small = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(small))
        using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(scaledSigma, scaledSigma) })
        using (var image = SKImage.FromBitmap(source))
        {
            canvas.DrawImage(image, SKRect.Create(0, 0, width, height), SKSamplingOptions.Default, paint);
        }

        var result = new SKBitmap(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(result))
        using (var image = SKImage.FromBitmap(small))
        {
            canvas.DrawImage(image, SKRect.Create(0, 0, source.Width, source.Height), SKSamplingOptions.Default, paint: null);
        }
        return result;
    }

    /// <summary>Scale so both sides are filled, cropping the overflow — no letterboxing.</summary>
    public static SKBitmap CoverFill(SKBitmap source, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        using var image = SKImage.FromBitmap(source);

        float scale = Math.Max(width / (float)source.Width, height / (float)source.Height);
        float w = source.Width * scale;
        float h = source.Height * scale;
        canvas.DrawImage(image, SKRect.Create((width - w) / 2f, (height - h) / 2f, w, h), SKSamplingOptions.Default, paint: null);
        return result;
    }

    /// <summary>Lay a flat colour over the bitmap; <paramref name="opacity"/> is 0..1.</summary>
    public static SKBitmap Tint(SKBitmap source, SKColor color, float opacity)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new SKBitmap(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, SKRect.Create(0, 0, source.Width, source.Height), SKSamplingOptions.Default, paint: null);

        using var paint = new SKPaint { Color = color.WithAlpha((byte)Math.Round(255 * Math.Clamp(opacity, 0f, 1f))) };
        canvas.DrawRect(SKRect.Create(0, 0, source.Width, source.Height), paint);
        return result;
    }

    /// <summary>Decode a file, or null when it is missing or undecodable.</summary>
    public static SKBitmap? TryDecodeFile(string path)
    {
        try
        {
            return SKBitmap.Decode(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return null;
        }
    }

    private static SKBitmap Copy(SKBitmap source)
    {
        var result = new SKBitmap(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, SKRect.Create(0, 0, source.Width, source.Height), SKSamplingOptions.Default, paint: null);
        return result;
    }
}
