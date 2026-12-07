namespace Starward.Codec.AVIF;

public struct avifDecoder
{
	public avifCodecChoice codecChoice;

	public int maxThreads;

	public avifDecoderSource requestedSource;

	public avifBool allowProgressive;

	public avifBool allowIncremental;

	public avifBool ignoreExif;

	public avifBool ignoreXMP;

	public uint imageSizeLimit;

	public uint imageDimensionLimit;

	public uint imageCountLimit;

	public avifStrictFlag strictFlags;

	public unsafe avifImage* image;

	public int imageIndex;

	public int imageCount;

	public avifProgressiveState progressiveState;

	public avifImageTiming imageTiming;

	public ulong timescale;

	public double duration;

	public ulong durationInTimescales;

	public int repetitionCount;

	public avifBool alphaPresent;

	public avifIOStats ioStats;

	public avifDiagnostics diag;

	public unsafe avifIO* io;

	private nint data;

	public avifBool imageSequenceTrackPresent;

	public avifImageContentTypeFlag imageContentToDecode;
}
