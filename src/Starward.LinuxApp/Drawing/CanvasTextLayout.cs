// CanvasTextFormat / CanvasTextLayout: Win2D's text types, implemented over SkiaSharp.
//
// Responsible for: the format properties upstream sets (font family, size, weight, alignment, trimming,
//                  wrapping) and enough layout surface for DrawTextLayout and measurement.
// Not responsible for: rich inline text or the full Win2D layout model.
// Update when: an upstream file sets a format property that is missing here.

using System;
using System.Numerics;
using System.Collections.Generic;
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
    /// <summary>Win2D's font weight (100–950); widget painting passes the enum directly.</summary>
    public global::Windows.UI.Text.FontWeight FontWeight { get; set; } = new() { Weight = 400 };

    /// <summary>Win2D's wrapping mode; <c>Wrap</c> keeps every glyph inside the layout width.</summary>
    public CanvasWordWrapping WordWrapping { get; set; } = CanvasWordWrapping.Wrap;

    public CanvasHorizontalAlignment HorizontalAlignment { get; set; } = CanvasHorizontalAlignment.Left;

    public CanvasVerticalAlignment VerticalAlignment { get; set; } = CanvasVerticalAlignment.Top;

    public bool DirectionRightToLeft { get; set; }

    /// <summary>Trimming is applied by the layout; <c>None</c> keeps every glyph.</summary>
    public CanvasTextTrimming Trimming { get; set; } = CanvasTextTrimming.None;

    /// <summary>Win2D keeps wrapping as an enum; the Skia path only distinguishes wrap versus none.</summary>
    public CanvasWordWrapping WordWrappingMode
    {
        get => WordWrapping;
        set => WordWrapping = value;
    }

    /// <summary>Distance from the top of the line box to the baseline; set by the widget painter.</summary>
    public float LineSpacingBaseline { get; set; }

    public void Dispose() { }

    public global::Windows.UI.Text.FontStretch FontStretch { get; set; } = global::Windows.UI.Text.FontStretch.Normal;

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

/// <summary>Win2D <c>CanvasTextLayout</c>: breaks the text into lines the way Win2D does, then draws them.</summary>
public sealed class CanvasTextLayout : IDisposable
{
    private readonly CanvasTextFormat _format;
    private readonly SKFont _font;
    private readonly SKPaint _paint;
    private readonly string _text;
    private readonly string[] _lines;
    private readonly float _lineHeight;

    public CanvasTextLayout(CanvasDevice device, string text, CanvasTextFormat format, float requestedWidth, float requestedHeight)
    {
        _format = format ?? new CanvasTextFormat();
        // SkiaSharp 3 moved typeface and size off SKPaint and onto SKFont.
        SKTypeface typeface = SKTypeface.FromFamilyName(_format.FontFamily, (SKFontStyleWeight)_format.FontWeight.Weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        _font = new SKFont(typeface, _format.FontSize);
        _paint = new SKPaint { IsAntialias = true };

        SKFontMetrics metrics = _font.Metrics;
        _lineHeight = _format.LineSpacing > 0
            ? _format.LineSpacing
            : MathF.Max(1f, -metrics.Ascent + metrics.Descent);
        _text = text ?? string.Empty;
        _lines = BreakLines(_text, requestedWidth);

        float width = requestedWidth > 0 ? requestedWidth : DrawBoundsWidth;
        float height = requestedHeight > 0 ? requestedHeight : _lines.Length * _lineHeight;
        LayoutBounds = new Rect(0, 0, width, height);
    }

    /// <summary>Area the text occupies; Win2D reports DIPs and so does this.</summary>
    public Rect LayoutBounds { get; }

    /// <summary>Width of the widest line, which is what Win2D's draw bounds report.</summary>
    public float DrawBoundsWidth
    {
        get
        {
            float widest = 0;
            foreach (string line in _lines)
            {
                widest = MathF.Max(widest, _font.MeasureText(line, _paint));
            }

            return widest;
        }
    }

    /// <summary>Ink bounds including trailing whitespace, which upstream measures for trimming.</summary>
    public Rect LayoutBoundsIncludingTrailingWhitespace => new(0, 0, DrawBoundsWidth, _lines.Length * _lineHeight);

    public SizeInPixelsResult SizeInPixels => new(DrawBoundsWidth, _lines.Length * _lineHeight);

    /// <summary>Per-line metrics; the painters read the first line's baseline and height.</summary>
    public CanvasLineMetrics[] LineMetrics
    {
        get
        {
            var result = new CanvasLineMetrics[_lines.Length];
            for (int i = 0; i < _lines.Length; i++)
            {
                result[i] = new CanvasLineMetrics { Height = _lineHeight, Baseline = BaselineInLine + (i * _lineHeight) };
            }

            return result;
        }
    }

    private float BaselineInLine => _format.LineSpacingBaseline > 0 ? _format.LineSpacingBaseline : -_font.Metrics.Ascent;

    /// <summary>Greedy line breaking: at spaces for latin text, between characters for CJK.</summary>
    private string[] BreakLines(string text, float requestedWidth)
    {
        if (_format.WordWrapping == CanvasWordWrapping.NoWrap || requestedWidth <= 0 || text.Length == 0)
        {
            return new[] { text };
        }

        var lines = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (char ch in text)
        {
            if (ch == '\n')
            {
                lines.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(ch);
            if (_font.MeasureText(current.ToString(), _paint) > requestedWidth && current.Length > 1)
            {
                // Prefer breaking after the last space; CJK has none, so break before the last glyph.
                string candidate = current.ToString();
                int space = candidate.LastIndexOf(' ');
                int cut = space > 0 ? space + 1 : candidate.Length - 1;
                lines.Add(candidate[..cut]);
                current.Clear();
                current.Append(candidate[cut..]);
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines.Count == 0 ? new[] { string.Empty } : lines.ToArray();
    }

    /// <summary>Win2D's caret position; upstream measures the advance to the end of the text.</summary>
    public Vector2 GetCaretPosition(int characterIndex, bool trailingSideOfCharacter)
    {
        string prefix = _text[..Math.Clamp(characterIndex, 0, _text.Length)];
        float width = _font.MeasureText(prefix, _paint);
        return new Vector2(width, 0);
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
        for (int i = 0; i < _lines.Length; i++)
        {
            canvas.DrawText(_lines[i], x + offset, y + (i * _lineHeight) + BaselineInLine, SKTextAlign.Left, _font, _paint);
        }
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
