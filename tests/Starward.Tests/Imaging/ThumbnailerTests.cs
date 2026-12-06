using SkiaSharp;
using Starward.Linux.Imaging;
using Xunit;

namespace Starward.Tests.Imaging;

public sealed class ThumbnailerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-thumb-" + Guid.NewGuid().ToString("N"));

    public ThumbnailerTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Scales_the_long_edge_and_keeps_the_aspect_ratio()
    {
        using var source = Png(800, 400);

        var bytes = Thumbnailer.Create(source, maxEdge: 200);

        Assert.NotNull(bytes);
        AssertSize(bytes!, 200, 100);
    }

    [Fact]
    public void Never_enlarges_a_small_image()
    {
        using var source = Png(64, 32);

        var bytes = Thumbnailer.Create(source, maxEdge: 320);

        Assert.NotNull(bytes);
        AssertSize(bytes!, 64, 32);
    }

    [Fact]
    public void Returns_null_for_bytes_that_are_not_an_image()
    {
        using var source = new MemoryStream("definitely not a png"u8.ToArray());

        Assert.Null(Thumbnailer.Create(source));
        Assert.Null(Thumbnailer.Measure(source));
    }

    [Fact]
    public void Crops_the_requested_region_and_clamps_it_to_the_image()
    {
        using var source = Png(300, 200);

        var bytes = Thumbnailer.Crop(source, new SKRectI(250, 150, 500, 500));

        Assert.NotNull(bytes);
        AssertSize(bytes!, 50, 50);
    }

    [Fact]
    public void A_region_outside_the_image_yields_nothing()
    {
        using var source = Png(100, 100);

        Assert.Null(Thumbnailer.Crop(source, new SKRectI(200, 200, 260, 260)));
    }

    [Fact]
    public void Jpeg_output_uses_the_requested_quality()
    {
        using var source = Png(400, 400);

        var png = Thumbnailer.Create(source, maxEdge: 128, ThumbnailFormat.Png)!;
        var jpeg = Thumbnailer.Create(source, maxEdge: 128, ThumbnailFormat.Jpeg, quality: 30)!;

        Assert.True(png.Length > jpeg.Length, $"png={png.Length}, jpeg={jpeg.Length}");
    }

    [Fact]
    public void Measures_without_decoding_pixels()
    {
        using var source = Png(123, 45);

        var size = Thumbnailer.Measure(source);

        Assert.Equal(new SKSizeI(123, 45), size);
    }

    [Fact]
    public void The_cache_reuses_the_thumbnail_and_notices_a_changed_file()
    {
        var path = Path.Combine(_root, "shot.png");
        using (var stream = Png(400, 200))
        {
            File.WriteAllBytes(path, stream.ToArray());
        }

        var cache = new ThumbnailCache(Path.Combine(_root, "thumb"));

        var first = cache.GetOrCreate(path, maxEdge: 100);
        Assert.NotNull(first);

        // Rewriting the source with the same name must invalidate the entry.
        using (var stream = Png(400, 200))
        {
            File.WriteAllBytes(path, stream.ToArray());
        }

        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        var second = cache.GetOrCreate(path, maxEdge: 100);

        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        Assert.Equal(2, Directory.GetFiles(cache.Directory).Length);
    }

    [Fact]
    public void The_cache_skips_missing_sources()
    {
        var cache = new ThumbnailCache(Path.Combine(_root, "thumb"));

        Assert.Null(cache.GetOrCreate(Path.Combine(_root, "nope.png")));
    }

    [Fact]
    public void Invalidating_removes_every_size_of_one_source()
    {
        var path = Path.Combine(_root, "shot.png");
        using (var stream = Png(400, 200))
        {
            File.WriteAllBytes(path, stream.ToArray());
        }

        var cache = new ThumbnailCache(Path.Combine(_root, "thumb"));
        cache.GetOrCreate(path, maxEdge: 100);
        cache.GetOrCreate(path, maxEdge: 200);
        Assert.Equal(2, Directory.GetFiles(cache.Directory).Length);

        cache.Invalidate(path);

        Assert.Empty(Directory.GetFiles(cache.Directory));
    }

    private static MemoryStream Png(int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.CornflowerBlue);
            using var paint = new SKPaint { Color = SKColors.Orange };
            canvas.DrawRect(0, 0, width / 2f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new MemoryStream(data.ToArray());
    }

    private static void AssertSize(byte[] bytes, int width, int height)
    {
        using var stream = new MemoryStream(bytes);
        var size = Thumbnailer.Measure(stream);
        Assert.Equal(new SKSizeI(width, height), size);
    }
}
