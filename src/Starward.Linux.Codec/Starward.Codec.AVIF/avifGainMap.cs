namespace Starward.Codec.AVIF;

public struct avifGainMap
{
	public unsafe avifImage* image;

	public FixedArray3<avifSignedFraction> gainMapMin;

	public FixedArray3<avifSignedFraction> gainMapMax;

	public FixedArray3<avifSignedFraction> gainMapGamma;

	public FixedArray3<avifSignedFraction> baseOffset;

	public FixedArray3<avifSignedFraction> alternateOffset;

	public avifUnsignedFraction baseHdrHeadroom;

	public avifUnsignedFraction alternateHdrHeadroom;

	public avifBool useBaseColorSpace;

	public avifRWData altICC;

	public avifColorPrimaries altColorPrimaries;

	public avifTransferCharacteristics altTransferCharacteristics;

	public avifMatrixCoefficients altMatrixCoefficients;

	public avifRange altYUVRange;

	public uint altDepth;

	public uint altPlaneCount;

	public avifContentLightLevelInformationBox altCLLI;
}
