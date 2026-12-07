namespace Starward.Codec.AVIF;

/// <summary>
/// 'pasp' from ISO/IEC 14496-12:2022 12.1.4.3
/// define the relative width and height of a pixel
/// </summary>
public struct avifPixelAspectRatioBox
{
	public uint HSpacing;

	public uint VSpacing;
}
