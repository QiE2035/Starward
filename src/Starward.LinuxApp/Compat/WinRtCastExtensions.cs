// WinRtCastExtensions: the WinRT `As<T>()` COM cast upstream uses to reach pixel buffers.
//
// Responsible for: giving `IMemoryBufferReference.As<T>()` a Linux body so upstream compiles, and
//                  naming the platform limit clearly when it runs.
// Not responsible for: providing the COM byte access itself — Linux has no WinRT COM projection.
// Update when: the accent-colour and thumbnail paths move onto SkiaSharp pixel buffers.

using System;

namespace WinRT;

/// <summary>
/// WinRT's COM cast. The Windows projection reaches <c>IMemoryBufferByteAccess</c> here; on Linux
/// nothing implements that interface, so the cast reports the limit instead of returning garbage.
/// </summary>
public static class CastExtensions
{
    /// <summary>WinRT projects <c>As&lt;T&gt;()</c> on its classes; this overload keeps that call shape.</summary>
    public static T As<T>(this global::Windows.Graphics.Capture.GraphicsCaptureItem value) where T : class
        => Cast<T>(value);

    public static T As<T>(this object value) where T : class => Cast<T>(value);

    private static T Cast<T>(object value) where T : class
    {
        if (value is T typed)
        {
            return typed;
        }

        throw new NotSupportedException(
            $"As<{typeof(T).Name}> needs the WinRT COM projection, which Linux does not provide; " +
            "pixel buffers are read through SkiaSharp on this platform.");
    }
}
