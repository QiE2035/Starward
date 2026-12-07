namespace Starward.Codec.JpegXL.CodeStream;

/// <summary>
/// Image orientation metadata.
/// Values 1..8 match the EXIF definitions.
/// The name indicates the operation to perform to transform from the encoded
/// image to the display image.
/// </summary>
public enum JxlOrientation
{
	/// <summary>
	/// No transformation.
	/// </summary>
	Identity = 1,
	/// <summary>
	/// Flip horizontally.
	/// </summary>
	FlipHorizontal,
	/// <summary>
	/// Rotate 180 degrees.
	/// </summary>
	Rotate180,
	/// <summary>
	/// Flip vertically.
	/// </summary>
	FlipVertical,
	/// <summary>
	/// Transpose (flip across top-left to bottom-right axis).
	/// </summary>
	Transpose,
	/// <summary>
	/// Rotate 90 degrees clockwise.
	/// </summary>
	Rotate90CW,
	/// <summary>
	/// Anti-transpose (flip across top-right to bottom-left axis).
	/// </summary>
	AntiTranspose,
	/// <summary>
	/// Rotate 90 degrees counter-clockwise.
	/// </summary>
	Rotate90CCW
}
