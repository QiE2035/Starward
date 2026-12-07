namespace Starward.Codec.AVIF;

public struct avifEncoder
{
	public avifCodecChoice codecChoice;

	public int maxThreads;

	public int speed;

	public int keyframeInterval;

	public ulong timescale;

	public int repetitionCount;

	public uint extraLayerCount;

	public int quality;

	public int qualityAlpha;

	public int minQuantizer;

	public int maxQuantizer;

	public int minQuantizerAlpha;

	public int maxQuantizerAlpha;

	public int tileRowsLog2;

	public int tileColsLog2;

	public avifBool autoTiling;

	public avifScalingMode scalingMode;

	public avifIOStats ioStats;

	public avifDiagnostics diag;

	private nint data;

	private nint csOptions;

	public int headerFormat;

	public int qualityGainMap;
}
