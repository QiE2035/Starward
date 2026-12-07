namespace Starward.Codec.UltraHdr;

/// <summary>
/// List of supported color transfers
/// </summary>
public enum UhdrColorTransfer
{
	/// <summary>
	/// Unspecified
	/// </summary>
	Unspecified = -1,
	/// <summary>
	/// Linear
	/// </summary>
	Linear,
	/// <summary>
	/// Hybrid log gamma
	/// </summary>
	HLG,
	/// <summary>
	/// Perceptual Quantizer
	/// </summary>
	PQ,
	/// <summary>
	/// sRGB Gamma
	/// </summary>
	SRGB
}
