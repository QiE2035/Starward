using Starward.Codec.JpegXL.Encode;

namespace Starward.Codec.JpegXL.CodeStream;

/// <summary>
/// The header of one displayed frame or non-coalesced layer.
/// </summary>
public struct JxlFrameHeader
{
	/// <summary>
	/// How long to wait after rendering in ticks. The duration in seconds of a
	/// tick is given by <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlAnimationHeader.TpsNumerator" /> and <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlAnimationHeader.TpsDenominator" />.
	/// </summary>
	public uint Duration = 0u;

	/// <summary>
	/// SMPTE timecode of the current frame in form 0xHHMMSSFF, or 0. The bits are
	/// interpreted from most-significant to least-significant as hour, minute,
	/// second, and frame. If timecode is nonzero, it is strictly larger than that
	/// of a previous frame with nonzero duration. These values are only available
	/// if <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlAnimationHeader.HaveTimeCodes" /> is <see langword="true" />.
	/// This value is only used if <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlAnimationHeader.HaveTimeCodes" /> is
	/// <see langword="true" />.
	/// </summary>
	public uint TimeCode = 0u;

	/// <summary>
	/// Length of the frame name in bytes, or 0 if no name.
	/// Excludes null termination character. This value is set by the decoder.
	/// For the encoder, this value is ignored and JxlEncoderSetFrameName is
	/// used instead to set the name and the length.
	/// </summary>
	public uint NameLength = 0u;

	/// <summary>
	/// Indicates this is the last animation frame. This value is set by the
	/// decoder to indicate no further frames follow. For the encoder, it is not
	/// required to set this value and it is ignored, JxlEncoderCloseFrames is
	/// used to indicate the last frame to the encoder instead.
	/// </summary>
	public JxlBool IsLast = default;

	/// <summary>
	/// Information about the layer in case of no coalescing.
	/// </summary>
	public JxlLayerInfo LayerInfo = default;

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlFrameHeader" /> struct.
	/// </summary>
	public JxlFrameHeader()
	{
		JxlEncoderNativeMethod.JxlEncoderInitFrameHeader(ref this);
	}
}
