// BitmapSize: Win2D's pixel-size pair, which upstream assigns straight into uint locals.
//
// Responsible for: exposing Width/Height as uint so `uint width = bitmap.SizeInPixels.Width` compiles.
// Not responsible for: DPI-aware sizes — that is Bounds/Size, which stay floating point.
// Update when: upstream starts using BitmapSize members beyond Width/Height.

namespace Microsoft.Graphics.Canvas;

/// <summary>Size of a bitmap in pixels.</summary>
public readonly struct BitmapSize
{
    public BitmapSize(int width, int height)
    {
        Width = (uint)width;
        Height = (uint)height;
    }

    public uint Width { get; }

    public uint Height { get; }
}
