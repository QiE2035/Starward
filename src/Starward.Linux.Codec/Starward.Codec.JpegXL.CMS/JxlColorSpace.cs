namespace Starward.Codec.JpegXL.CMS;

/// <summary>
/// Color space of the image data.
/// </summary>
public enum JxlColorSpace
{
	/// <summary>
	/// Tristimulus RGB
	/// </summary>
	RGB,
	/// <summary>
	/// Luminance based, the primaries in <see cref="T:Starward.Codec.JpegXL.CMS.JxlColorEncoding" /> must be ignored.
	/// This value implies that <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo.NumColorChannels" /> is 1, any
	/// other value implies <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo.NumColorChannels" /> is 3.
	/// </summary>
	Gray,
	/// <summary>
	/// XYB (opsin) color space
	/// </summary>
	XYB,
	/// <summary>
	/// None of the other table entries describe the color space appropriately
	/// </summary>
	Unknown
}
