using SkiaSharp;
using Starward.Linux.Imaging;
using Xunit;

namespace Starward.Tests.Imaging;

public sealed class ImageEffectsTests
{
    [Fact]
    public void Blur_smooths_the_edges_of_a_checkerboard()
    {
        using var source = Checkerboard(120, 120, 6);
        using var blurred = ImageEffects.Blur(source, sigma: 12f, downscale: 4);

        Assert.Equal(source.Width, blurred.Width);
        Assert.Equal(source.Height, blurred.Height);
        Assert.True(Variance(blurred) < Variance(source) / 4, "blur should flatten the checkerboard");
    }

    [Fact]
    public void Blur_keeps_the_overall_brightness()
    {
        using var source = Checkerboard(80, 80, 4);
        using var blurred = ImageEffects.Blur(source, sigma: 8f);

        Assert.InRange(AverageBrightness(blurred), AverageBrightness(source) - 6, AverageBrightness(source) + 6);
    }

    [Fact]
    public void Zero_sigma_is_a_copy()
    {
        using var source = Checkerboard(16, 16, 2);
        using var same = ImageEffects.Blur(source, sigma: 0f);

        Assert.Equal(source.GetPixel(3, 3), same.GetPixel(3, 3));
        Assert.NotSame(source, same);
    }

    [Fact]
    public void Cover_fill_crops_instead_of_letterboxing()
    {
        using var wide = Checkerboard(width: 400, height: 100, cell: 10);
        using var filled = ImageEffects.CoverFill(wide, 200, 200);

        Assert.Equal(200, filled.Width);
        Assert.Equal(200, filled.Height);
        // Every row must carry the artwork; a letterbox would leave black bands at the top/bottom.
        Assert.True(filled.GetPixel(100, 2).Alpha > 200);
        Assert.True(filled.GetPixel(100, 197).Alpha > 200);
    }

    [Fact]
    public void Tint_shifts_colour_towards_the_overlay()
    {
        using var grey = Solid(8, 8, new SKColor(64, 64, 64));
        using var tinted = ImageEffects.Tint(grey, new SKColor(200, 20, 20), opacity: 0.5f);

        var pixel = tinted.GetPixel(4, 4);
        Assert.True(pixel.Red > 100, $"expected red to rise, got {pixel}");
        Assert.True(pixel.Green < 60, $"expected green to stay low, got {pixel}");
    }

    [Fact]
    public void Missing_files_decode_to_null()
    {
        Assert.Null(ImageEffects.TryDecodeFile("/nonexistent/background.png"));
    }

    private static SKBitmap Checkerboard(int width, int height, int cell)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var light = new SKPaint { Color = new SKColor(230, 230, 230) };
        using var dark = new SKPaint { Color = new SKColor(30, 30, 30) };
        canvas.Clear(SKColors.White);
        for (int y = 0; y < height; y += cell)
        {
            for (int x = 0; x < width; x += cell)
            {
                canvas.DrawRect(SKRect.Create(x, y, cell, cell), (x / cell + y / cell) % 2 == 0 ? light : dark);
            }
        }
        return bitmap;
    }

    private static SKBitmap Solid(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        return bitmap;
    }

    private static double AverageBrightness(SKBitmap bitmap)
    {
        double sum = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                sum += (p.Red + p.Green + p.Blue) / 3.0;
            }
        }
        return sum / (bitmap.Width * bitmap.Height);
    }

    private static double Variance(SKBitmap bitmap)
    {
        double mean = AverageBrightness(bitmap);
        double sum = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                double value = (p.Red + p.Green + p.Blue) / 3.0;
                sum += (value - mean) * (value - mean);
            }
        }
        return sum / (bitmap.Width * bitmap.Height);
    }
}

public sealed class JxrDecodingTests
{
    /// <summary>
    /// Skia has no JPEG XR codec; run with <c>STARWARD_JXR=&lt;file&gt;</c> to prove it on a real asset.
    /// </summary>
    [Fact]
    public void Skia_cannot_decode_the_hdr_preview_assets()
    {
        var path = Environment.GetEnvironmentVariable("STARWARD_JXR");
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        Assert.True(File.Exists(path));
        Assert.Null(ImageEffects.TryDecodeFile(path));
    }
}

public sealed class BackgroundPreview
{
    /// <summary>
    /// Writes a blurred-background preview when <c>STARWARD_BG_PREVIEW</c> and <c>STARWARD_BG_SOURCE</c>
    /// are set, so the compositing chain can be eyeballed without the app shell.
    /// </summary>
    [Fact]
    public void Writes_a_preview_when_asked_to()
    {
        var destination = Environment.GetEnvironmentVariable("STARWARD_BG_PREVIEW");
        var sourcePath = Environment.GetEnvironmentVariable("STARWARD_BG_SOURCE");
        if (string.IsNullOrEmpty(destination) || string.IsNullOrEmpty(sourcePath))
        {
            return;
        }

        using var source = ImageEffects.TryDecodeFile(sourcePath);
        Assert.NotNull(source);

        using var covered = ImageEffects.CoverFill(source!, 1280, 720);
        using var blurred = ImageEffects.Blur(covered, sigma: 45f, downscale: 6);
        using var tinted = ImageEffects.Tint(blurred, new SKColor(18, 22, 34), 0.35f);

        // A vignette keeps the acrylic look the Win2D background paints.
        using var canvas = new SKCanvas(tinted);
        using (var vignette = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(
                new SKPoint(640, 360), 800f,
                [new SKColor(0, 0, 0, 0), new SKColor(0, 0, 0, 140)],
                [0.55f, 1f],
                SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRect(SKRect.Create(0, 0, 1280, 720), vignette);
        }

        using var final = SKImage.FromBitmap(tinted);
        using var data = final.Encode(SKEncodedImageFormat.Png, 95);
        File.WriteAllBytes(destination, data.ToArray());
        Assert.True(new FileInfo(destination).Length > 0);
    }
}
