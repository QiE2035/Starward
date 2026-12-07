namespace Starward.Codec.AVIF;

public enum avifPixelFormat
{
	/// <summary>
	/// No YUV pixels are present. Alpha plane can still be present.
	/// </summary>
	None,
	YUV444,
	YUV422,
	YUV420,
	YUV400,
	Count
}
