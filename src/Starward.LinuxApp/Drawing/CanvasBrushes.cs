// Microsoft.Graphics.Canvas.Brushes: the namespace upstream imports for Win2D brush types.
//
// Responsible for: making `using Microsoft.Graphics.Canvas.Brushes;` resolve, including the
//                  CanvasGradientStop the widget card painter builds its colour curves from.
// Not responsible for: Win2D brush objects.
// Update when: upstream starts using a concrete type from this namespace.

namespace Microsoft.Graphics.Canvas.Brushes;

/// <summary>One colour stop on a gradient, as Win2D declares it.</summary>
public struct CanvasGradientStop
{
    public float Position;
    public global::Windows.UI.Color Color;
}
