namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// The result of <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlSignatureCheck(System.IntPtr,System.UIntPtr)" />.
/// </summary>
public enum JxlSignature
{
	/// <summary>
	/// Not enough bytes were passed to determine if a valid signature was found.
	/// </summary>
	NotEnoughBytes,
	/// <summary>
	/// No valid JPEG XL header was found.
	/// </summary>
	Invalid,
	/// <summary>
	/// A valid JPEG XL codestream signature was found, that is a JPEG XL image without container.
	/// </summary>
	CodeStream,
	/// <summary>
	/// A valid container signature was found, that is a JPEG XL image embedded in a box format container.
	/// </summary>
	Container
}
