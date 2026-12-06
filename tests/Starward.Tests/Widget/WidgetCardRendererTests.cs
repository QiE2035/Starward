using SkiaSharp;
using Starward.Linux.Widget;
using Xunit;

namespace Starward.Tests.Widget;

public sealed class WidgetCardRendererTests
{
    private static readonly IReadOnlyList<WidgetRow> Rows =
    [
        new("每日委托", "4/4"),
        new("探索派遣", "5/5"),
        new("洞天宝钱", "2,400/2,400"),
        new("树脂", "120/160", ValueColor: new SKColor(255, 212, 96)),
    ];

    private static WidgetCardSpec Spec(string game = "genshin") => new()
    {
        Game = game,
        Nickname = "旅行者",
        UpdatedAt = "更新于 01:55",
        Stamina = 152,
        StaminaMax = 160,
        RefillText = "02:14:07 后回满",
        Rows = Rows,
        BaseColor = new SKColor(52, 70, 102),
    };

    [Fact]
    public void Renders_at_the_design_size()
    {
        using var bitmap = WidgetCardRenderer.Render(Spec());

        Assert.Equal(600, bitmap.Width);
        Assert.Equal(608, bitmap.Height);
    }

    [Fact]
    public void The_panel_darkens_the_area_it_covers()
    {
        using var bitmap = WidgetCardRenderer.Render(Spec());

        var above = AverageBrightness(bitmap, 40, 300, 520, 40);
        var inside = AverageBrightness(bitmap, 40, 400, 520, 40);

        Assert.True(inside < above, $"panel {inside:F1} should be darker than art {above:F1}");
    }

    [Fact]
    public void Text_actually_lands_on_the_canvas()
    {
        using var bitmap = WidgetCardRenderer.Render(Spec());

        // The chip is translucent black, so white glyphs are the brightest thing in its band.
        var bright = CountPixels(bitmap, 24, 14, 320, 60, p => p.Red > 200 && p.Green > 200 && p.Blue > 200);

        Assert.True(bright > 150, $"expected glyph pixels in the chip, got {bright}");
    }

    [Fact]
    public void Rows_paint_their_value_colour()
    {
        using var bitmap = WidgetCardRenderer.Render(Spec());

        var goldish = CountPixels(bitmap, 380, 520, 200, 60, p => p.Red > 200 && p.Green > 170 && p.Blue < 160);

        Assert.True(goldish > 20, $"expected the gold value colour, got {goldish} pixels");
    }

    [Fact]
    public void Artwork_is_cropped_to_cover_the_card()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sw-widget-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var artPath = Path.Combine(folder, "art.png");
            WriteSolidPng(artPath, 1200, 200, SKColors.Crimson);

            using var bitmap = WidgetCardRenderer.Render(Spec() with { ArtPath = artPath });

            // Top-left corner carries artwork, so it must not be the plain base colour.
            var pixel = bitmap.GetPixel(2, 2);
            Assert.True(pixel.Red > 100 && pixel.Green < 80, $"expected crimson artwork, got {pixel}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_missing_artwork_file_falls_back_to_the_base_colour()
    {
        using var control = WidgetCardRenderer.Render(Spec());
        using var bitmap = WidgetCardRenderer.Render(Spec() with { ArtPath = "/nonexistent/art.png" });

        Assert.Equal(control.GetPixel(2, 2), bitmap.GetPixel(2, 2));
    }

    [Theory]
    [InlineData("genshin")]
    [InlineData("starrail")]
    [InlineData("zzz")]
    public void Every_layout_key_renders(string game)
    {
        using var bitmap = WidgetCardRenderer.Render(Spec(game));

        Assert.Equal(600, bitmap.Width);
        Assert.True(bitmap.GetPixel(300, 600).Alpha > 0);
    }

    [Fact]
    public void Long_nicknames_are_ellipsized_instead_of_overflowing_the_chip()
    {
        var spec = Spec() with { Nickname = new string('长', 60) };
        using var bitmap = WidgetCardRenderer.Render(spec);

        // Nothing bright should appear beyond the chip's maximum width of 320 + x 24.
        var bright = CountPixels(bitmap, 360, 14, 240, 60, p => p.Red > 240 && p.Green > 240 && p.Blue > 240);
        Assert.Equal(0, bright);
    }

    private static double AverageBrightness(SKBitmap bitmap, int x, int y, int w, int h)
    {
        double sum = 0;
        int count = 0;
        for (int yy = y; yy < y + h; yy++)
        {
            for (int xx = x; xx < x + w; xx++)
            {
                var p = bitmap.GetPixel(xx, yy);
                sum += (p.Red + p.Green + p.Blue) / 3.0;
                count++;
            }
        }
        return sum / count;
    }

    private static int CountPixels(SKBitmap bitmap, int x, int y, int w, int h, Func<SKColor, bool> predicate)
    {
        int count = 0;
        for (int yy = y; yy < Math.Min(y + h, bitmap.Height); yy++)
        {
            for (int xx = x; xx < Math.Min(x + w, bitmap.Width); xx++)
            {
                if (predicate(bitmap.GetPixel(xx, yy)))
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static void WriteSolidPng(string path, int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
    }
}

public sealed class WidgetCardPreview
{
    /// <summary>
    /// Writes a preview PNG when <c>STARWARD_WIDGET_PREVIEW</c> names the destination; used to eyeball
    /// the card during migration without a widget host.
    /// </summary>
    [Fact]
    public void Writes_a_preview_when_asked_to()
    {
        var destination = Environment.GetEnvironmentVariable("STARWARD_WIDGET_PREVIEW");
        if (string.IsNullOrEmpty(destination))
        {
            return;
        }

        var spec = new WidgetCardSpec
        {
            Game = Environment.GetEnvironmentVariable("STARWARD_WIDGET_GAME") ?? "genshin",
            Nickname = "旅行者",
            UpdatedAt = "更新于 01:59",
            Stamina = 152,
            StaminaMax = 160,
            RefillText = "02:10:33 后回满",
            ArtPath = Environment.GetEnvironmentVariable("STARWARD_WIDGET_ART"),
            Rows =
            [
                new("每日委托", "4/4"),
                new("探索派遣", "5/5"),
                new("洞天宝钱", "2,400/2,400"),
                new("树脂", "120/160", ValueColor: new SKColor(255, 212, 96)),
            ],
        };

        using var bitmap = WidgetCardRenderer.Render(spec);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(destination, data.ToArray());
        Assert.True(new FileInfo(destination).Length > 0);
    }
}
