namespace Starward.Codec.AVIF;

public struct avifImage
{
	public uint width;

	public uint height;

	public uint depth;

	public avifPixelFormat yuvFormat;

	public avifRange yuvRange;

	public avifChromaSamplePosition yuvChromaSamplePosition;

	public FixedArray3<nint> yuvPlanes;

	public FixedArray3<uint> yuvRowBytes;

	public avifBool imageOwnsYUVPlanes;

	public nint alphaPlane;

	public uint alphaRowBytes;

	public avifBool imageOwnsAlphaPlane;

	public avifBool alphaPremultiplied;

	public avifRWData icc;

	public avifColorPrimaries colorPrimaries;

	public avifTransferCharacteristics transferCharacteristics;

	public avifMatrixCoefficients matrixCoefficients;

	public avifContentLightLevelInformationBox clli;

	public avifTransformFlag transformFlags;

	public avifPixelAspectRatioBox pasp;

	public avifCleanApertureBox clap;

	public avifImageRotation irot;

	public avifImageMirror imir;

	public avifRWData exif;

	public avifRWData xmp;

	public unsafe avifImageItemProperty* properties;

	public nuint numProperties;

	public unsafe avifGainMap* gainMap;
}
