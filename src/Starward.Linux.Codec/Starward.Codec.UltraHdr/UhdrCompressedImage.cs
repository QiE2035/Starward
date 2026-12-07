namespace Starward.Codec.UltraHdr;

/// <summary>
/// Compressed Image Descriptor
/// </summary>
public struct UhdrCompressedImage
{
	/// <summary>
	/// Pointer to a block of data to decode
	/// </summary>
	public nint Data;

	/// <summary>
	/// size of the data buffer
	/// </summary>
	public ulong DataSize;

	/// <summary>
	/// maximum size of the data buffer
	/// </summary>
	public ulong Capacity;

	/// <summary>
	/// Color Gamut
	/// </summary>
	public UhdrColorGamut ColorGamut;

	/// <summary>
	/// Color Transfer
	/// </summary>
	public UhdrColorTransfer ColorTransfer;

	/// <summary>
	/// Color Range
	/// </summary>
	public UhdrColorRange ColorRange;
}
