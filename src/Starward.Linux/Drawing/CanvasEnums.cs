// CanvasEnums: the Win2D enums upstream Starward actually names, kept verbatim.
    //
    // Responsible for: giving upstream call sites the enum members they spell (interpolation, alpha mode,
    //                  buffer precision, file format) so no call site needs editing.
    // Not responsible for: behaviour. Each enum is interpreted by CanvasBitmap / CanvasDrawingSession.
    // Update when: an upstream file names a member that is missing here (the compiler will say which).

    using System;

    namespace Microsoft.Graphics.Canvas
    {
    /// <summary>Win2D <c>CanvasAlphaMode</c>.</summary>
    public enum CanvasAlphaMode
    {
        Premultiplied = 0,
        Straight = 1,
        Ignore = 2,
    }

    /// <summary>Win2D <c>CanvasBufferPrecision</c>.</summary>
    public enum CanvasBufferPrecision
    {
        Precision8UIntNormalized = 0,
        Precision8UIntNormalizedSrgb = 1,
        Precision16UIntNormalized = 2,
        Precision16Float = 3,
    }

    /// <summary>Win2D <c>CanvasImageInterpolation</c>.</summary>
    public enum CanvasImageInterpolation
    {
        NearestNeighbor = 0,
        Linear = 1,
        Cubic = 2,
        MultiSampleLinear = 3,
        Anisotropic = 4,
        HighQualityCubic = 5,
    }

    /// <summary>Win2D <c>CanvasBitmapFileFormat</c>.</summary>
    public enum CanvasBitmapFileFormat
    {
        Auto = 0,
        Png = 1,
        Jpeg = 2,
        Bmp = 3,
        Gif = 4,
        Tiff = 5,
    }

    /// <summary>Win2D <c>CanvasUnits</c>.</summary>
    public enum CanvasUnits
    {
        Dips = 0,
        Pixels = 1,
    }

    /// <summary>Win2D <c>CanvasTextAntialiasing</c>.</summary>
    public enum CanvasTextAntialiasing
    {
        Auto = 0,
        Aliased = 1,
        Grayscale = 2,
        ClearType = 3,
    }
}

/// <summary>Win2D declares the text enums under <c>Microsoft.Graphics.Canvas.Text</c>.</summary>
namespace Microsoft.Graphics.Canvas.Text
{
    /// <summary>Win2D <c>CanvasWordWrapping</c>.</summary>
    public enum CanvasWordWrapping
    {
        Wrap = 0,
        NoWrap = 1,
        EmergencyBreak = 2,
        WholeWord = 3,
        Character = 4,
    }

    /// <summary>Win2D <c>CanvasLineSpacingMode</c>.</summary>
    public enum CanvasLineSpacingMode
    {
        Default = 0,
        Uniform = 1,
        Proportional = 2,
    }

    public enum CanvasDrawTextOptions
    {
        Default = 0,
        NoPixelSnapping = 1,
        Clip = 2,
        EnableColorFont = 4,
    }
}

namespace Microsoft.Graphics.Canvas
{
    /// <summary>Win2D <c>CanvasDeviceLostReason</c>; a Skia device has no loss events.</summary>
    public enum CanvasDeviceLostReason
    {
        None = 0,
        Unknown = 1,
        DeviceRemoved = 2,
        DeviceReset = 3,
        DriverInternalError = 4,
    }
}
