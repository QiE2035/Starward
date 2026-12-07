// ICanvasImage: the Win2D drawable abstraction, so upstream can pass bitmaps, render targets and
// (later) effects to the same DrawImage call.
//
// Responsible for: the members CanvasDrawingSession.DrawImage needs from any drawable.
// Not responsible for: owning pixels — implementations do that.
// Update when: an effect class joins the seam.

using Microsoft.Graphics.Canvas;
using SkiaSharp;
using Windows.Foundation;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>ICanvasImage</c> surface that upstream call sites rely on.</summary>
public interface ICanvasImage : global::Windows.Graphics.Effects.IGraphicsEffectSource
{
    /// <summary>Bounds in device independent pixels.</summary>
    Rect Bounds { get; }

    /// <summary>Size in device independent pixels.</summary>
    Size Size { get; }

    /// <summary>Size in physical pixels.</summary>
    BitmapSize SizeInPixels { get; }

    /// <summary>Backing Skia surface; the Linux seam's own escape hatch.</summary>
    SKImage ToSkImage();
}
