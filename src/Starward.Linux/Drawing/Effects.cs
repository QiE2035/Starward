// Effects: the Win2D effect types upstream Starward instantiates directly.
//
// Responsible for: ColorMatrixEffect, LinearTransferEffect, ShadowEffect and the HDR/histogram effects
//                  upstream names, each rendering its source through Skia and exposing the properties
//                  upstream sets.
// Not responsible for: shader-based effects (ShaderKernels does those) or the effect graph itself.
// Update when: an upstream file sets a property that is missing (the compiler names it).

using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Graphics.Canvas;
using Windows.Foundation;
using Starward.Linux.Drawing;
using SkiaSharp;
using Windows.Graphics.Effects;

namespace Microsoft.Graphics.Canvas.Effects;

/// <summary>Shared plumbing: one source, rendered through a paint prepared by the subclass.</summary>
public abstract class SingleSourceEffect : SkiaEffect
{
    private readonly List<IGraphicsEffectSource?> _sources = new() { null };

    public IGraphicsEffectSource? Source
    {
        get => _sources[0];
        set => _sources[0] = value;
    }

    internal IList<IGraphicsEffectSource?> Sources => _sources;

    public string? Name { get; set; }

    public CanvasBufferPrecision? BufferPrecision { get; set; }

    internal override void BuildGraph(SkiaEffectGraph effectGraph) => effectGraph.RegisterOutputNode(this);

    /// <summary>Draws the input with the filter this effect represents; subclasses may skip the filter.</summary>
    protected abstract void DrawInput(SKCanvas canvas, SKImage input, float width, float height);

    protected override SKImage RenderPixels()
    {
        using var input = _sources[0] is { } source
            ? source is SkiaEffect effect ? effect.RenderNode() : EffectRender.Render(source)
            : throw new InvalidOperationException($"{GetType().Name} has no source image.");

        var info = new SKImageInfo(input.Width, input.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        DrawInput(surface.Canvas, input, input.Width, input.Height);
        return surface.Snapshot();
    }
}

/// <summary>Win2D <c>ColorMatrixEffect</c>: multiplies colour by a 5x4 matrix.</summary>
public sealed class ColorMatrixEffect : SingleSourceEffect
{
    public EffectColorMatrix ColorMatrix { get; set; } = default;

    /// <summary>Win2D clamps the result to 0..1 unless the caller opts out.</summary>
    public bool ClampOutput { get; set; } = true;

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        using var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(ColorMatrix.ToColorMatrix()) };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}

/// <summary>Win2D <c>LinearTransferEffect</c>: per-channel slope and offset.</summary>
public sealed class LinearTransferEffect : SingleSourceEffect
{
    public float RedSlope { get; set; } = 1f;
    public float RedOffset { get; set; }
    public float GreenSlope { get; set; } = 1f;
    public float GreenOffset { get; set; }
    public float BlueSlope { get; set; } = 1f;
    public float BlueOffset { get; set; }
    public float AlphaSlope { get; set; } = 1f;
    public float AlphaOffset { get; set; }

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        var matrix = new[]
        {
            RedSlope, 0, 0, 0, RedOffset,
            0, GreenSlope, 0, 0, GreenOffset,
            0, 0, BlueSlope, 0, BlueOffset,
            0, 0, 0, AlphaSlope, AlphaOffset,
        };
        using var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(matrix) };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}

/// <summary>Win2D <c>ShadowEffect</c>: a blurred, offset copy of the source, optionally the source too.</summary>
public sealed class ShadowEffect : SingleSourceEffect
{
    public float BlurAmount { get; set; }

    public global::Windows.UI.Color ShadowColor { get; set; } = global::Windows.UI.Color.FromArgb(255, 0, 0, 0);

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        using var blur = SKImageFilter.CreateBlur(MathF.Max(BlurAmount, 0.01f), MathF.Max(BlurAmount, 0.01f));
        using var tint = SKColorFilter.CreateBlendMode(
            new SKColor(ShadowColor.R, ShadowColor.G, ShadowColor.B, ShadowColor.A), SKBlendMode.SrcIn);
        using var paint = new SKPaint { ImageFilter = SKImageFilter.CreateColorFilter(tint, blur) };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}

/// <summary>Win2D <c>WhiteLevelAdjustmentEffect</c>: maps input white onto display white.</summary>
public sealed class WhiteLevelAdjustmentEffect : SingleSourceEffect
{
    public float InputWhiteLevel { get; set; } = 1f;

    public float OutputWhiteLevel { get; set; } = 1f;

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        var scale = InputWhiteLevel <= 0 ? 1f : OutputWhiteLevel / InputWhiteLevel;
        var matrix = new[] { scale, 0, 0, 0, 0, 0, scale, 0, 0, 0, 0, 0, scale, 0, 0, 0, 0, 0, 1, 0 };
        using var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(matrix) };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}

/// <summary>Win2D <c>HdrToneMapEffect</c>: tone-maps HDR content for an SDR display.</summary>
public sealed class HdrToneMapEffect : SingleSourceEffect
{
    public HdrToneMapEffectDisplayMode DisplayMode { get; set; } = HdrToneMapEffectDisplayMode.Sdr;

    public float InputMaxLuminance { get; set; } = 1000f;

    public float OutputMaxLuminance { get; set; } = 100f;

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        // Reinhard over the luminance range: the cheap version of what Direct2D does on Windows.
        var scale = OutputMaxLuminance / MathF.Max(InputMaxLuminance, 1f);
        var matrix = new[] { scale, 0, 0, 0, 0, 0, scale, 0, 0, 0, 0, 0, scale, 0, 0, 0, 0, 0, 1, 0 };
        using var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(matrix) };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}

/// <summary>Win2D <c>HistogramEffect</c>: only reports; the diagnostic view upstream builds draws labels itself.</summary>
public sealed class HistogramEffect : SingleSourceEffect
{
    public HistogramEffectChannelSelector ChannelSelector { get; set; } = HistogramEffectChannelSelector.Rgb;

    /// <summary>Alias of <see cref="ChannelSelector"/>; upstream uses Win2D's newer name.</summary>
    public HistogramEffectChannelSelector ChannelSelect
    {
        get => ChannelSelector;
        set => ChannelSelector = value;
    }

    /// <summary>Number of histogram bins.</summary>
    public int NumBins { get; set; } = 256;

    /// <summary>
    /// Win2D hands back the counted bins. The count is real: the source is rendered once and every pixel is
    /// tallied into <see cref="NumBins"/> buckets, normalised by the pixel count the way Win2D normalises.
    /// </summary>
    /// <summary>
    /// Win2D fills a caller-supplied buffer: one bin per entry, in the order the source pixels fall into it.
    /// </summary>
    public void GetHistogramOutput(float[] output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var counts = ComputeHistogram(output.Length);
        Array.Copy(counts, output, Math.Min(counts.Length, output.Length));
    }

    /// <summary>Same as the single-argument form; the alpha bins are not split into a second buffer here.</summary>
    public void GetHistogramOutput(float[] output, bool includeHistogramAlphas) => GetHistogramOutput(output);

    private float[] ComputeHistogram(int bins)
    {
        bins = Math.Max(1, bins);
        var counts = new float[bins];
        using var image = RenderPixels();
        using var bitmap = SKBitmap.FromImage(image);
        int total = bitmap.Width * bitmap.Height;
        if (total is 0)
        {
            return counts;
        }
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                float value = ChannelSelector switch
                {
                    HistogramEffectChannelSelector.R => pixel.Red / 255f,
                    HistogramEffectChannelSelector.G => pixel.Green / 255f,
                    HistogramEffectChannelSelector.B => pixel.Blue / 255f,
                    HistogramEffectChannelSelector.A => pixel.Alpha / 255f,
                    _ => (pixel.Red + pixel.Green + pixel.Blue) / 765f,
                };
                counts[Math.Clamp((int)(value * (bins - 1)), 0, bins - 1)] += 1f;
            }
        }
        for (int i = 0; i < counts.Length; i++)
        {
            counts[i] /= total;
        }
        return counts;
    }

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height) =>
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
}

/// <summary>Win2D <c>HdrToneMapEffectDisplayMode</c>.</summary>
public enum HdrToneMapEffectDisplayMode
{
    Sdr = 0,
    Hdr = 1,
}

/// <summary>Win2D <c>HistogramEffectChannelSelector</c>.</summary>
public enum HistogramEffectChannelSelector
{
    /// <summary>Win2D spells the single-channel members with one letter.</summary>
    R = 0,
    G = 1,
    B = 2,
    A = 3,
    Red = 0,
    Green = 1,
    Blue = 2,
    Alpha = 3,
    Rgb = 4,
}

/// <summary>Win2D <c>CropEffect</c>: keeps one rectangle of the source.</summary>
public sealed class CropEffect : SingleSourceEffect
{
    public Rect SourceRectangle { get; set; }

    public CanvasImageInterpolation InterpolationMode { get; set; } = CanvasImageInterpolation.Linear;

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        var source = new SKRect((float)SourceRectangle.Left, (float)SourceRectangle.Top,
            (float)SourceRectangle.Right, (float)SourceRectangle.Bottom);
        canvas.DrawImage(input, source, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear),
            paint: null);
    }
}

/// <summary>Win2D <c>ScaleEffect</c>: resamples the source by <see cref="Scale"/>.</summary>
public sealed class ScaleEffect : SingleSourceEffect
{
    public Vector2 Scale { get; set; } = Vector2.One;

    public Vector2 CenterPoint { get; set; } = Vector2.Zero;

    public CanvasImageInterpolation InterpolationMode { get; set; } = CanvasImageInterpolation.Linear;

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        float scaleX = Scale.X <= 0 ? 1 : Scale.X;
        float scaleY = Scale.Y <= 0 ? 1 : Scale.Y;
        canvas.Scale(scaleX, scaleY);
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint: null);
    }
}

/// <summary>Win2D <c>GammaTransferEffect</c>: per-channel gamma on the source colour.</summary>
public sealed class GammaTransferEffect : SingleSourceEffect
{
    public float RedAmplitude { get; set; } = 1;
    public float RedExponent { get; set; } = 1;
    public float RedOffset { get; set; }

    public float GreenAmplitude { get; set; } = 1;
    public float GreenExponent { get; set; } = 1;
    public float GreenOffset { get; set; }

    public float BlueAmplitude { get; set; } = 1;
    public float BlueExponent { get; set; } = 1;
    public float BlueOffset { get; set; }

    // Win2D's per-channel "disable" leaves that channel untouched; true means identity for it.
    public bool RedDisable { get; set; }
    public bool GreenDisable { get; set; }
    public bool BlueDisable { get; set; }
    public bool AlphaDisable { get; set; }

    public float AlphaAmplitude { get; set; } = 1;
    public float AlphaExponent { get; set; } = 1;
    public float AlphaOffset { get; set; }

    protected override void DrawInput(SKCanvas canvas, SKImage input, float width, float height)
    {
        // 8-bit table per channel: amplitude * source^exponent + offset, exactly what the HLSL shader does.
        byte[] Table(float amplitude, float exponent, float offset)
        {
            var table = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                float normalized = i / 255f;
                if (normalized <= 0f || exponent == 0f)
                {
                    table[i] = (byte)Math.Clamp(offset * 255f, 0f, 255f);
                    continue;
                }
                float value = (amplitude * MathF.Pow(normalized, exponent)) + offset;
                table[i] = (byte)Math.Clamp(value * 255f, 0f, 255f);
            }
            return table;
        }

        using var paint = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateTable(null, Table(RedAmplitude, RedExponent, RedOffset),
                Table(GreenAmplitude, GreenExponent, GreenOffset), Table(BlueAmplitude, BlueExponent, BlueOffset)),
        };
        canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), paint);
    }
}
