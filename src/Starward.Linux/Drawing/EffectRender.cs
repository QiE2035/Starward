// EffectRender: turns any effect graph node into pixels.
//
// Responsible for: flattening effects, bitmaps, render targets and command lists into one SKImage,
//                  plus the small conversions the effect code shares.
// Not responsible for: effect maths.
// Update when: a new drawable type joins the effect graph.

using System;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using SkiaSharp;
using Windows.Graphics.Effects;

namespace Microsoft.Graphics.Canvas;

/// <summary>Renders any graph node to pixels, flattening effects on the way down.</summary>
internal static class EffectRender
{
    public static SKImage Render(IGraphicsEffectSource node)
    {
        return node switch
        {
            SkiaEffect effect => effect.RenderNode(),
            ICanvasImage image => image.ToSkImage(),
            _ => throw new NotSupportedException($"{node?.GetType().Name ?? "null"} cannot be rendered."),
        };
    }

    public static SKBitmap ToBitmap(IGraphicsEffectSource node)
    {
        using var image = Render(node);
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        return bitmap;
    }

    public static SKBitmap CreateBitmap(int width, int height) =>
        new(new SKImageInfo(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Unpremul));

    public static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
}
