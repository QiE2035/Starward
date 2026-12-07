// Microsoft.Graphics.Canvas.Brushes: the namespace upstream imports for Win2D brush types.
//
// Responsible for: making `using Microsoft.Graphics.Canvas.Brushes;` resolve; upstream's widget
//                  card painter only names XAML brushes, never a Win2D brush type.
// Not responsible for: Win2D brush objects.
// Update when: upstream starts using a concrete type from this namespace.

namespace Microsoft.Graphics.Canvas.Brushes;
