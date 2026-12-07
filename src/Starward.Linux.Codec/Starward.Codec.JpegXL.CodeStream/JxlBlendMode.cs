namespace Starward.Codec.JpegXL.CodeStream;

/// <summary>
/// Frame blend modes.
/// When decoding, if coalescing is enabled (default), this can be ignored.
/// </summary>
public enum JxlBlendMode
{
	/// <summary>
	/// Replace blend mode
	/// </summary>
	Replace,
	/// <summary>
	/// Add blend mode
	/// </summary>
	Add,
	/// <summary>
	/// Blend mode
	/// </summary>
	Blend,
	/// <summary>
	/// Multiply-add blend mode
	/// </summary>
	MulAdd,
	/// <summary>
	/// Multiply blend mode
	/// </summary>
	Mul
}
