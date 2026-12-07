using Starward.Codec.JpegXL.Encode;

namespace Starward.Codec.JpegXL.CodeStream;

/// <summary>
/// The information about blending the color channels or a single extra channel.
/// When decoding, if coalescing is enabled (default), this can be ignored and
/// the blend mode is considered to be <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlBlendMode.Replace" />.
/// When encoding, these settings apply to the pixel data given to the encoder.
/// </summary>
public struct JxlBlendInfo
{
	/// <summary>
	/// Blend mode.
	/// </summary>
	public JxlBlendMode blendMode = JxlBlendMode.Replace;

	/// <summary>
	/// Reference frame ID to use as the 'bottom' layer (0-3).
	/// </summary>
	public uint Source = 0u;

	/// <summary>
	/// Which extra channel to use as the 'alpha' channel for blend modes
	/// <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlBlendMode.Blend" /> and <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlBlendMode.MulAdd" />.
	/// </summary>
	public uint Alpha = 0u;

	/// <summary>
	/// Clamp values to [0,1] for the purpose of blending.
	/// </summary>
	public JxlBool Clamp = default;

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBlendInfo" /> struct.
	/// </summary>
	public JxlBlendInfo()
	{
		JxlEncoderNativeMethod.JxlEncoderInitBlendInfo(ref this);
	}
}
