// WidgetComServer: the Linux stand-in for upstream's COM widget activation server.
//
// Responsible for: keeping the upstream widget classes compiling. Windows starts widget providers
//                  by instantiating a registered COM class; there is nothing to register outside COM.
// Not responsible for: hosting widgets. Start() reports failure, so the widget provider process is
//                      never entered and desktop widgets stay unavailable on Linux.
// Update when: a desktop-widget host exists on Linux, or upstream stops routing through COM.

namespace Starward.Features.Widget;

public static class WidgetComServer
{
    /// <summary>No COM class can be registered here; callers treat false as "widgets unavailable".</summary>
    public static bool Start() => false;

    /// <summary>Keep-alive timer for the COM server; nothing to keep alive.</summary>
    public static void ResetTimer() { }
}
