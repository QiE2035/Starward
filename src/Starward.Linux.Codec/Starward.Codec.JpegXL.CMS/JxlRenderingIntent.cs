namespace Starward.Codec.JpegXL.CMS;

/// <summary>
/// Rendering intent for color encoding, as specified in ISO 15076-1:2010
/// </summary>
public enum JxlRenderingIntent
{
	/// <summary>
	/// Perceptual
	/// </summary>
	Perceptual,
	/// <summary>
	/// Media-relative colorimetric
	/// </summary>
	Relative,
	/// <summary>
	/// Saturation
	/// </summary>
	Saturation,
	/// <summary>
	/// ICC-absolute colorimetric
	/// </summary>
	Absolute
}
