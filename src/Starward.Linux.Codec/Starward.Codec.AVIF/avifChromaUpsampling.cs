namespace Starward.Codec.AVIF;

public enum avifChromaUpsampling
{
	/// <summary>
	/// Chooses best trade off of speed/quality (uses BILINEAR libyuv if available,
	/// or falls back to NEAREST libyuv if available, or falls back to BILINEAR built-in)
	/// </summary>
	Automatic,
	/// <summary>
	/// Chooses speed over quality (same as NEAREST)
	/// </summary>
	Fastest,
	/// <summary>
	///  Chooses the best quality upsampling, given settings (same as BILINEAR)
	/// </summary>
	BestQuality,
	/// <summary>
	///   Uses nearest-neighbor filter
	/// </summary>
	Nearest,
	/// <summary>
	/// Uses bilinear filter
	/// </summary>
	Bilinear
}
