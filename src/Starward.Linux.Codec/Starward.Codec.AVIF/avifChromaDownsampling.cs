namespace Starward.Codec.AVIF;

public enum avifChromaDownsampling
{
	/// <summary>
	/// Chooses best trade off of speed/quality (same as AVERAGE)
	/// </summary>
	Automatic,
	/// <summary>
	/// Chooses speed over quality (same as AVERAGE)
	/// </summary>
	Fastest,
	/// <summary>
	/// Chooses the best quality upsampling (same as AVERAGE)
	/// </summary>
	BestQuality,
	/// <summary>
	/// Uses averaging filter
	/// </summary>
	Average,
	/// <summary>
	/// Uses sharp yuv filter (libsharpyuv), available for 4:2:0 only, ignored for 4:2:2
	/// </summary>
	SharpYUV
}
