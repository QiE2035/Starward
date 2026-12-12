// CanvasDevice: Win2D's device handle, reduced to what upstream needs on Linux.
//
// Responsible for: being the shared device singleton upstream passes to every CanvasBitmap /
//                  CanvasRenderTarget / CanvasSwapChain constructor, and answering the size limits
//                  those constructors check.
// Not responsible for: any GPU state. SkiaSharp owns GPU surfaces where it needs them; this type carries
//                      no resources and disposing it does nothing.
// Update when: upstream starts using device members that are not listed here.

using System;
using SkiaSharp;
using Windows.Graphics.DirectX;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>CanvasDevice</c>, backed by nothing: SkiaSharp owns all real resources.</summary>
public sealed class CanvasDevice : IDisposable, global::Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice
{
    private static readonly CanvasDevice _shared = new();

    /// <summary>
    /// A Skia device is never lost, so the reason is always <c>None</c>; upstream reads it to decide whether
    /// to rebuild its swap chain, and "never lost" is the truthful answer on this backend.
    /// </summary>
    public CanvasDeviceLostReason GetDeviceLostReason() => CanvasDeviceLostReason.None;

    /// <summary>Win2D's device is also an <c>IDirect3DDevice</c>; the DirectX trim hook has no Skia counterpart.</summary>
    public void Trim() { }


    public CanvasDevice(bool forceSoftwareRenderer)
    {
        ForceSoftwareRenderer = forceSoftwareRenderer;
    }

    /// <summary>True when the caller asked for software rendering; the Skia device is always software here.</summary>
    internal bool ForceSoftwareRenderer { get; }

    private CanvasDevice()
    {
    }

    /// <summary>The process-wide device upstream obtains with <c>CanvasDevice.GetSharedDevice()</c>.</summary>
    public static CanvasDevice GetSharedDevice() => _shared;

    /// <summary>Largest bitmap side Skia accepts on this build; upstream uses it to reject huge captures.</summary>
    public int MaxBitmapSizeInPixels => 16384;

    /// <summary>Device DPI. Skia draws in pixels, so this is fixed at the nominal 96.</summary>
    public float Dpi => 96;

    /// <summary>Win2D raises this when the GPU device goes away; Skia surfaces simply fail to allocate.</summary>
    public event global::Windows.Foundation.TypedEventHandler<CanvasDevice, object>? DeviceLost;

    /// <summary>Not needed by upstream; kept so the Win2D shape is complete for future call sites.</summary>
    public void RaiseDeviceLost() => DeviceLost?.Invoke(this, new object());

    public void Dispose()
    {
        // Nothing to release: the shared device owns no native resource.
    }

    /// <summary>Maps a Win2D pixel format to the Skia colour type that stores the same bits.</summary>
    internal static SKColorType ToColorType(DirectXPixelFormat format) => format switch
    {
        DirectXPixelFormat.B8G8R8A8UIntNormalized => SKColorType.Bgra8888,
        DirectXPixelFormat.R8G8B8A8UIntNormalized => SKColorType.Rgba8888,
        DirectXPixelFormat.R16G16B16A16UIntNormalized => SKColorType.Rgba16161616,
        DirectXPixelFormat.R16G16B16A16Float => SKColorType.RgbaF16,
        DirectXPixelFormat.R32G32B32A32Float => SKColorType.RgbaF32,
        _ => throw new NotSupportedException($"no Skia colour type matches {format}"),
    };

    /// <summary>Bytes per pixel that <paramref name="format"/> occupies.</summary>
    internal static int BytesPerPixel(DirectXPixelFormat format) => format switch
    {
        DirectXPixelFormat.B8G8R8A8UIntNormalized or DirectXPixelFormat.R8G8B8A8UIntNormalized => 4,
        DirectXPixelFormat.R16G16B16A16UIntNormalized or DirectXPixelFormat.R16G16B16A16Float => 8,
        DirectXPixelFormat.R32G32B32A32Float => 16,
        _ => throw new NotSupportedException($"no pixel size for {format}"),
    };
}
