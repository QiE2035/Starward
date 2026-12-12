// CanvasBitmap: Win2D's immutable bitmap, implemented over SkiaSharp.
//
// Responsible for: the creation/loading/saving members upstream calls (LoadAsync, CreateFromBytes,
//                  CreateFromColors, SaveAsync, Bounds/Size/SizeInPixels/Format/Dpi, pixel readback).
// Not responsible for: drawing (CanvasDrawingSession) or effects (Effects/).
// Update when: an upstream file calls a member that is missing; the compiler names it.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.Storage.Streams;
using Windows.UI;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>CanvasBitmap</c> backed by an <see cref="SKBitmap"/>.</summary>
public class CanvasBitmap : ICanvasImage, global::Windows.Graphics.Effects.IGraphicsEffectSource,
    global::Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface, IDisposable
{

    /// <summary>
    /// The Direct3D surface description Win2D reports. Skia pixels are described by their own info, so the
    /// numbers are derived from it rather than from a GPU resource.
    /// </summary>
    public global::Windows.Graphics.DirectX.Direct3D11.Direct3DSurfaceDescription Description => new()
    {
        Width = (int)SizeInPixels.Width,
        Height = (int)SizeInPixels.Height,
        Format = Format,
        MultisampleDescription = default,
    };
    /// <summary>Pixels, in the colour type the Win2D format maps to.</summary>
    protected SKBitmap _bitmap;

    /// <summary>Set when <see cref="_bitmap"/> borrows a caller-owned buffer (CreateFromBytes).</summary>
    private byte[]? _pinnedBytes;

    private readonly float _dpi;

    /// <summary>Builds an empty bitmap of the given size; render targets subclass this.</summary>
    protected CanvasBitmap(int width, int height, float dpi, DirectXPixelFormat format)
    {
        _dpi = dpi <= 0 ? 96 : dpi;
        Format = format;
        _bitmap = new SKBitmap(new SKImageInfo(width, height, CanvasDevice.ToColorType(format), SKAlphaType.Premul));
    }

    private CanvasBitmap(SKBitmap bitmap, DirectXPixelFormat format, float dpi)
    {
        _bitmap = bitmap;
        _dpi = dpi;
        Format = format;
    }

    private CanvasBitmap(byte[] pixels, int width, int height, float dpi, DirectXPixelFormat format, bool copy)
    {
        _dpi = dpi <= 0 ? 96 : dpi;
        Format = format;
        int expected = width * height * CanvasDevice.BytesPerPixel(format);
        if (pixels.Length < expected)
        {
            throw new ArgumentException($"need {expected} bytes for {width}x{height} {format}, got {pixels.Length}", nameof(pixels));
        }

        var info = new SKImageInfo(width, height, CanvasDevice.ToColorType(format), SKAlphaType.Premul);
        if (copy)
        {
            _bitmap = new SKBitmap(info);
            System.Runtime.InteropServices.Marshal.Copy(pixels, 0, _bitmap.GetPixels(), expected);
        }
        else
        {
            _pinnedBytes = pixels;
            _bitmap = new SKBitmap();
            unsafe
            {
                fixed (byte* pointer = pixels)
                {
                    _bitmap.InstallPixels(info, (IntPtr)pointer, info.RowBytes);
                }
            }
        }
    }

    /// <summary>Pixel format this bitmap was created with.</summary>
    public DirectXPixelFormat Format { get; }

    /// <summary>Resolution in dots per inch; Win2D derives the DIP size from it.</summary>
    public float Dpi => _dpi;

    public BitmapSize SizeInPixels => new(_bitmap.Width, _bitmap.Height);

    public Size Size => new(_bitmap.Width * 96f / _dpi, _bitmap.Height * 96f / _dpi);

    public Rect Bounds => new(0, 0, Size.Width, Size.Height);

    /// <summary>Backing Skia bitmap; the seam's escape hatch for drawing code.</summary>
    public SKBitmap SkiaBitmap => _bitmap;

    /// <summary>
    /// Win2D wraps a D3D surface in a bitmap. Here the only surfaces that exist are our own bitmaps, so the
    /// pixels are copied into a fresh bitmap rather than aliased.
    /// </summary>
    public static CanvasBitmap CreateFromDirect3D11Surface(CanvasDevice device, global::Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface surface)
        => CreateFromDirect3D11Surface(device, surface, 96f);

    public static CanvasBitmap CreateFromDirect3D11Surface(CanvasDevice device, global::Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface surface, float dpi)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (surface is not CanvasBitmap source)
        {
            throw new NotSupportedException($"{surface?.GetType().Name ?? "null"} is not a bitmap this backend can wrap.");
        }
        var copy = new SKBitmap(source._bitmap.Info);
        using (var canvas = new SKCanvas(copy))
        {
            canvas.DrawBitmap(source._bitmap, 0, 0);
        }
        return new CanvasBitmap(copy, source.Format, dpi);
    }

    public SKImage ToSkImage() => SKImage.FromBitmap(_bitmap);

    /// <summary>Loads a bitmap from a file path; jxr is not decodable by Skia and throws.</summary>
    public static Task<CanvasBitmap> LoadAsync(CanvasDevice device, string fileName) =>
        LoadAsync(device, fileName, 96);

    public static async Task<CanvasBitmap> LoadAsync(CanvasDevice device, string fileName, float dpi)
    {
        byte[] bytes = await File.ReadAllBytesAsync(fileName).ConfigureAwait(false);
        return FromEncoded(bytes, dpi, fileName);
    }

    /// <summary>Loads a bitmap from a WinRT stream, the overload upstream feeds with <c>AsRandomAccessStream</c>.</summary>
    public static async Task<CanvasBitmap> LoadAsync(CanvasDevice device, IRandomAccessStream stream)
    {
        using var memory = new MemoryStream();
        using (var input = stream.AsStreamForRead())
        {
            await input.CopyToAsync(memory).ConfigureAwait(false);
        }
        return FromEncoded(memory.ToArray(), 96, "stream");
    }

    private static CanvasBitmap FromEncoded(byte[] bytes, float dpi, string origin)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            throw new NotSupportedException($"Skia cannot decode {origin} (jxr needs the HDR path, not ImageSharp-style decoding)");
        }

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidOperationException($"decoding {origin} failed: {result}");
        }

        var loaded = new CanvasBitmap(info.Width, info.Height, dpi, DirectXPixelFormat.R8G8B8A8UIntNormalized);
        bitmap.CopyTo(loaded._bitmap, SKColorType.Rgba8888);
        bitmap.Dispose();
        return loaded;
    }

    /// <summary>Wraps raw pixels without copying; the buffer must outlive the bitmap.</summary>
    public static CanvasBitmap CreateFromBytes(CanvasDevice device, byte[] pixels, int width, int height, DirectXPixelFormat format) =>
        new(pixels, width, height, 96, format, copy: false);

    public static CanvasBitmap CreateFromBytes(CanvasDevice device, byte[] pixels, int width, int height, DirectXPixelFormat format, float dpi) =>
        new(pixels, width, height, dpi, format, copy: false);

    /// <summary>Copies a colour array into a new bitmap, the shape upstream uses for generated images.</summary>
    public static CanvasBitmap CreateFromColors(CanvasDevice device, Color[] colors, int width, int height) =>
        CreateFromColors(device, colors, width, height, 96);

    public static unsafe CanvasBitmap CreateFromColors(CanvasDevice device, Color[] colors, int width, int height, float dpi)
    {
        if (colors.Length < width * height)
        {
            throw new ArgumentException($"need {width * height} colours, got {colors.Length}", nameof(colors));
        }

        var result = new CanvasBitmap(width, height, dpi, DirectXPixelFormat.R8G8B8A8UIntNormalized);
        byte* destination = (byte*)result._bitmap.GetPixels();
        for (int i = 0; i < width * height; i++)
        {
            Color color = colors[i];
            destination[i * 4 + 0] = color.R;
            destination[i * 4 + 1] = color.G;
            destination[i * 4 + 2] = color.B;
            destination[i * 4 + 3] = color.A;
        }
        return result;
    }

    /// <summary>Raw pixels, exactly as stored (no format conversion).</summary>
    public byte[] GetPixelBytes()
    {
        var bytes = new byte[_bitmap.RowBytes * _bitmap.Height];
        System.Runtime.InteropServices.Marshal.Copy(_bitmap.GetPixels(), bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>Pixels as an 8-bit RGBA colour array, which is what upstream's callers want.</summary>
    public Color[] GetPixelColors()
    {
        using var rgba = _bitmap.Copy(SKColorType.Rgba8888);
        var colors = new Color[_bitmap.Width * _bitmap.Height];
        var buffer = new byte[4];
        for (int y = 0; y < _bitmap.Height; y++)
        {
            for (int x = 0; x < _bitmap.Width; x++)
            {
                SKColor pixel = rgba.GetPixel(x, y);
                colors[y * _bitmap.Width + x] = Color.FromArgb(pixel.Alpha, pixel.Red, pixel.Green, pixel.Blue);
            }
        }
        return colors;
    }

    /// <summary>
    /// Replaces the pixels with a decoded frame, scaling it to this bitmap's size.
    /// </summary>
    /// <remarks>
    /// Responsible for: copying a BGRA frame (the layout libvlc hands out) into this bitmap.
    /// Not responsible for: decoding — the caller owns the video decoder.
    /// Update when: another pixel format needs to be accepted.
    /// </remarks>
    public void SetPixelBytes(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0 || height <= 0)
        {
            return;
        }
        int expected = width * height * 4;
        if (pixels.Length < expected)
        {
            throw new ArgumentException($"need {expected} bytes for {width}x{height} BGRA, got {pixels.Length}", nameof(pixels));
        }
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var frame = new SKBitmap();
        unsafe
        {
            fixed (byte* pointer = pixels)
            {
                frame.InstallPixels(info, (IntPtr)pointer, info.RowBytes);
            }
        }
        using var canvas = new SKCanvas(_bitmap);
        canvas.DrawBitmap(frame, SKRect.Create(_bitmap.Width, _bitmap.Height));
        canvas.Flush();
    }

    public Task SaveAsync(string fileName) => SaveAsync(fileName, CanvasBitmapFileFormat.Auto);

    public Task SaveAsync(string fileName, CanvasBitmapFileFormat fileFormat, float quality = 0.9f) =>
        SaveAsync(File.Create(fileName), fileFormat, quality);

    public async Task SaveAsync(IRandomAccessStream stream, CanvasBitmapFileFormat fileFormat, float quality = 0.9f)
    {
        using var output = stream.AsStreamForWrite();
        await SaveAsync(output, fileFormat, quality).ConfigureAwait(false);
    }

    /// <summary>Encodes through Skia; <c>Auto</c> means PNG, which is lossless and always available.</summary>
    public Task SaveAsync(Stream stream, CanvasBitmapFileFormat fileFormat, float quality = 0.9f)
    {
        SKEncodedImageFormat format = fileFormat switch
        {
            CanvasBitmapFileFormat.Jpeg => SKEncodedImageFormat.Jpeg,
            CanvasBitmapFileFormat.Bmp => SKEncodedImageFormat.Bmp,
            CanvasBitmapFileFormat.Gif => SKEncodedImageFormat.Gif,
            CanvasBitmapFileFormat.Tiff => SKEncodedImageFormat.Wbmp,
            _ => SKEncodedImageFormat.Png,
        };
        using SKImage image = SKImage.FromBitmap(_bitmap);
        using SKData data = image.Encode(format, (int)Math.Clamp(quality * 100f, 1f, 100f));
        data.SaveTo(stream);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _bitmap.Dispose();
        _pinnedBytes = null;
        GC.SuppressFinalize(this);
    }
}
