// Microsoft.Graphics.Canvas.Brushes: the namespace upstream imports for Win2D brush types.
//
// Responsible for: making `using Microsoft.Graphics.Canvas.Brushes;` resolve, including the
//                  CanvasGradientStop the widget card painter builds its colour curves from.
// Not responsible for: Win2D's radial/composite brushes (add them when upstream needs them).
// Update when: upstream starts using a concrete type from this namespace.

using System;
using SkiaSharp;

namespace Microsoft.Graphics.Canvas.Brushes;

/// <summary>One colour stop on a gradient, as Win2D declares it.</summary>
public struct CanvasGradientStop
{
    public float Position;
    public global::Windows.UI.Color Color;
}

/// <summary>Win2D <c>CanvasLinearGradientBrush</c>: the two-stop fade upstream paints over cards.</summary>
public sealed class CanvasLinearGradientBrush : IDisposable
{
    private readonly global::Microsoft.Graphics.Canvas.CanvasDevice _device;
    private readonly CanvasGradientStop[] _stops;

    public CanvasLinearGradientBrush(global::Microsoft.Graphics.Canvas.CanvasDevice device, CanvasGradientStop[] stops)
    {
        _device = device;
        _stops = stops;
        if (_stops.Length > 0)
        {
            StartColor = _stops[0].Color;
            EndColor = _stops[^1].Color;
            StartPoint = global::System.Numerics.Vector2.Zero;
            EndPoint = new global::System.Numerics.Vector2(1, 0);
        }
    }

    public CanvasGradientStop[] GradientStops
    {
        get => _stops;
        set => Array.Copy(value, _stops, Math.Min(value.Length, _stops.Length));
    }

    public global::System.Numerics.Vector2 StartPoint { get; set; }

    public global::System.Numerics.Vector2 EndPoint { get; set; }

    public global::Windows.UI.Color StartColor { get; set; } = global::Windows.UI.Color.FromArgb(255, 0, 0, 0);

    public global::Windows.UI.Color EndColor { get; set; } = global::Windows.UI.Color.FromArgb(0, 0, 0, 0);

    /// <summary>Skia paint for this brush over the given area; the gradient follows Start/End points.</summary>
    internal SKPaint CreatePaint(global::System.Numerics.Vector2 origin, global::System.Numerics.Vector2 size)
    {
        var start = new SKPoint(origin.X + (StartPoint.X * size.X / Math.Max(1, 1)), origin.Y + (StartPoint.Y * size.Y));
        var end = new SKPoint(origin.X + (EndPoint.X * size.X), origin.Y + (EndPoint.Y * size.Y));
        if (start == end)
        {
            end = new SKPoint(start.X, start.Y + size.Y);
        }

        var shader = SKShader.CreateLinearGradient(
            start,
            end,
            new[] { ToSkColor(StartColor), ToSkColor(EndColor) },
            new[] { 0f, 1f },
            SKShaderTileMode.Clamp);
        return new SKPaint { Shader = shader, IsAntialias = true };
    }

    private static SKColor ToSkColor(global::Windows.UI.Color color) => new(color.R, color.G, color.B, color.A);

    public void Dispose() { }
}
