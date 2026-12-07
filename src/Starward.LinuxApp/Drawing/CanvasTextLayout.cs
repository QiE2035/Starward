// CanvasTextFormat / CanvasTextLayout: Win2D's text types, implemented over SkiaSharp.
//
// Responsible for: the format properties upstream sets (font family, size, weight, alignment, trimming,
//                  wrapping) and enough layout surface for DrawTextLayout and measurement.
// Not responsible for: rich inline text or the full Win2D layout model.
// Update when: an upstream file sets a format property that is missing here.

using System;
using SkiaSharp;
using Windows.Foundation;
using Windows.UI;

namespace Microsoft.Graphics.Canvas.Text;

/// <summary>Win2D <c>CanvasTextFormat</c> reduced to the properties upstream assigns.</summary>
public sealed class CanvasTextFormat : IDisposable
{
    public string FontFamily { get; set; } = "Noto Sans CJK SC";

    public float FontSize { get; set; } = 14;

    /// <summary>Win2D font weights are multiples of 100; Skia takes a 1–1000 scale as well.</summary>
    public int FontWeight { get; set; } = 400;

    public bool WordWrapping { get; set; } = true;

    public CanvasHorizontalAlignment HorizontalAlignment { get; set; } = CanvasHorizontalAlignment.Left;

    public CanvasVerticalAlignment VerticalAlignment { get; set; } = CanvasVerticalAlignment.Top;

    public bool DirectionRightToLeft { get; set; }

    /// <summary>Trimming is applied by the layout; <c>None</c> keeps every glyph.</summary>
    public CanvasTextTrimming Trimming { get; set; } = CanvasTextTrimming.None;

    /// <summary>Win2D keeps wrapping as an enum; the Skia path only distinguishes wrap versus none.</summary>
    public CanvasWordWrapping WordWrappingMode
    {
        get => WordWrapping ? CanvasWordWrapping.Wrap : CanvasWordWrapping.NoWrap;
        set => WordWrapping = value != CanvasWordWrapping.NoWrap;
    }

    /// <summary>Distance from the top of the line box to the baseline; set by the widget painter.</summary>
    public float LineSpacingBaseline { get; set; }

    public void Dispose() { }

    public int FontStretch { get; set; } = 5;

    public global::Windows.UI.Text.FontStyle FontStyle { get; set; } = global::Windows.UI.Text.FontStyle.Normal;

    /// <summary>Extra space between lines, interpreted with <see cref="LineSpacingMode"/>.</summary>
    public float LineSpacing { get; set; }

    public CanvasLineSpacingMode LineSpacingMode { get; set; } = CanvasLineSpacingMode.Default;

    public string LocaleName { get; set; } = string.Empty;

    public CanvasDrawTextOptions Options { get; set; } = CanvasDrawTextOptions.Default;
}

public enum CanvasHorizontalAlignment
{
    Left = 0,
    Center = 1,
    Right = 2,
    Justified = 3,
}

public enum CanvasVerticalAlignment
{
    Top = 0,
    Center = 1,
    Bottom = 2,
}

public enum CanvasTextTrimming
{
    None = 0,
    CharacterEllipsis = 1,
    WordEllipsis = 2,
}

/// <summary>Win2D <c>CanvasTextLayout</c>; measures once, draws with the same Skia font.</summary>
public sealed class CanvasTextLayout : IDisposable
{
    private readonly string _text;
    private readonly CanvasTextFormat _format;
    private readonly SKFont _font;
    private readonly SKPaint _paint;

    public CanvasTextLayout(CanvasDevice device, string text, CanvasTextFormat format, float requestedWidth, float requestedHeight)
    {
        _text = text ?? string.Empty;
        _format = format ?? new CanvasTextFormat();
        // SkiaSharp 3 moved typeface and size off SKPaint and onto SKFont.
        SKTypeface typeface = SKTypeface.FromFamilyName(_format.FontFamily, (SKFontStyleWeight)_format.FontWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        _font = new SKFont(typeface, _format.FontSize);
        _paint = new SKPaint { IsAntialias = true };

        float measured = _font.MeasureText(_text, _paint);
        SKFontMetrics metrics = _font.Metrics;
        float width = requestedWidth > 0 ? requestedWidth : measured;
        float height = requestedHeight > 0 ? requestedHeight : (float)(metrics.Descent - metrics.Ascent);
        LayoutBounds = new Rect(0, 0, width, height);
    }

    /// <summary>Area the text occupies; Win2D reports DIPs and so does this.</summary>
    public Rect LayoutBounds { get; }

    /// <summary>Horizontal advance of the laid out text, used by upstream for centring.</summary>
    public float DrawBoundsWidth => _font.MeasureText(_text, _paint);

    public SizeInPixelsResult SizeInPixels => new(DrawBoundsWidth, (float)(_font.Metrics.Descent - _font.Metrics.Ascent));

    /// <summary>Per-line metrics; the painters read the first line's baseline and height.</summary>
    public CanvasLineMetrics[] LineMetrics
    {
        get
        {
            var metrics = _font.Metrics;
            float height = MathF.Max(1, -metrics.Ascent + metrics.Descent);
            int lines = Math.Max(1, (int)MathF.Round((float)LayoutBounds.Height / height));
            var result = new CanvasLineMetrics[lines];
            for (int i = 0; i < lines; i++)
            {
                result[i] = new CanvasLineMetrics { Height = height, Baseline = -metrics.Ascent + (i * height) };
            }
            return result;
        }
    }

    internal void Draw(SKCanvas canvas, float x, float y, SKColor color, bool antialias)
    {
        _paint.IsAntialias = antialias;
        _paint.Color = color;
        float offset = _format.HorizontalAlignment switch
        {
            CanvasHorizontalAlignment.Center => (float)((LayoutBounds.Width - DrawBoundsWidth) / 2f),
            CanvasHorizontalAlignment.Right => (float)(LayoutBounds.Width - DrawBoundsWidth),
            _ => 0f,
        };
        // Skia draws from the baseline; Win2D hands a top-left corner.
        canvas.DrawText(_text, x + offset, y - _font.Metrics.Ascent, SKTextAlign.Left, _font, _paint);
    }

    public void Dispose()
    {
        _font.Dispose();
        _paint.Dispose();
    }
}

/// <summary>Win2D <c>SizeInPixels</c> style result pair.</summary>
public readonly record struct SizeInPixelsResult(float Width, float Height);

/// <summary>One line of laid-out text, as Win2D reports it.</summary>
public struct CanvasLineMetrics
{
    public float Height;
    public float Baseline;
    public float CharacterCountLowerBound;
    public float CharacterCountUpperBound;
    public float NewlineLength;
    public bool IsTrimmed;
}
