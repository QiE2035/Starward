using System;

namespace Starward.Codec.AVIF;

public struct avifRGBImage
{
	public uint width;

	public uint height;

	public uint depth;

	public avifRGBFormat format;

	public avifChromaUpsampling chromaUpsampling;

	public avifChromaDownsampling chromaDownsampling;

	public avifBool avoidLibYUV;

	public avifBool ignoreAlpha;

	public avifBool alphaPremultiplied;

	public avifBool isFloat;

	public int maxThreads;

	public nint pixels;

	public uint rowBytes;

	public unsafe ReadOnlySpan<byte> GetPixelBytes()
	{
		if (pixels == IntPtr.Zero)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>((void*)pixels, (int)(rowBytes * height));
	}
}
