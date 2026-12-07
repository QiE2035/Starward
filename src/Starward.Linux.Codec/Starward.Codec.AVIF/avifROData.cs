using System;

namespace Starward.Codec.AVIF;

public record struct avifROData
{
	public readonly nint Data;

	public nuint Size;

	public unsafe ReadOnlySpan<byte> AsSpan()
	{
		return new ReadOnlySpan<byte>((void*)Data, (int)Size);
	}
}
