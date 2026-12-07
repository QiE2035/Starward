// ScrollViewerExtensions: the Linux stand-in for upstream's WinRT COM interop helper.
//
// Responsible for: keeping upstream screenshot code compiling — it asks the ScrollViewer to ignore
//                  pointer-wheel events while zoomed in.
// Not responsible for: that behaviour. Upstream reads an undocumented WinRT private interface
//                      (7cc9bcb8-...) through a raw vtable call; neither exists outside WinRT, so
//                      wheel events are never suppressed and the property always reads false.
// Update when: a supported way to suppress wheel scrolling appears, or upstream stops needing it.

using Microsoft.UI.Xaml.Controls;

namespace Starward.Features.Screenshot;

public static class ScrollViewerExtensions
{
    public static bool GetArePointerWheelEventsIgnored(this ScrollViewer scrollViewer) => false;

    public static void SetArePointerWheelEventsIgnored(this ScrollViewer scrollViewer, bool value) { }
}
