// MarshalInspectable: WinRT's managed-to-native inspectable marshaller.
//
// Responsible for: the one call upstream makes (`MarshalInspectable<T>.FromManaged`), which returns the
//                  inspectable for a managed object. Linux has no COM apartment, so the object is returned
//                  unchanged and callers that only need a reference keep working.
// Not responsible for: reference counting or ABI handles; nothing on this platform consumes them.
// Update when: an upstream file calls another member of the marshaller.

using System;

namespace WinRT;

/// <summary>Stand-in for <c>WinRT.MarshalInspectable&lt;T&gt;</c> on a platform without COM.</summary>
public static class MarshalInspectable<T> where T : class
{
    /// <summary>
    /// WinUI hands the widget host an inspectable pointer; there is no widget host on Linux, so asking for
    /// one is a programming error rather than something to fake.
    /// </summary>
    public static nint FromManaged(T value) => throw new NotSupportedException("Linux has no widget host to hand an inspectable to.");

    public static T FromAbi(nint value) => throw new NotSupportedException("Linux has no inspectable ABI handle.");
}
