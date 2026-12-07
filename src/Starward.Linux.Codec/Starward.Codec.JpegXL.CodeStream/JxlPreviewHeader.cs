namespace Starward.Codec.JpegXL.CodeStream;

/// <summary>
/// The codestream preview header
/// </summary>
public struct JxlPreviewHeader
{
	/// <summary>
	/// Preview width in pixels
	/// </summary>
	public uint XSize;

	/// <summary>
	/// Preview height in pixels
	/// </summary>
	public uint YSize;
}
