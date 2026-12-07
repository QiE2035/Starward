// CanvasEffects: the Win2D effect types the port provides on top of Skia.
//
// Responsible for: ColorMatrixEffect (a plain 5x4 colour transform) and the shared renderer that
//                  flattens any effect graph node into pixels.
// Not responsible for: the effect base classes and PixelShaderEffect<T> — those live in the
//                      ComputeSharp.D2D1.WinUI namespace, where upstream expects them.
// Update when: another Win2D effect type is used by upstream.

using System;
using System.Collections.Generic;
using Microsoft.Graphics.Canvas;
using SkiaSharp;
using Windows.Foundation;
using Windows.Graphics.Effects;

namespace Microsoft.Graphics.Canvas.Effects;
