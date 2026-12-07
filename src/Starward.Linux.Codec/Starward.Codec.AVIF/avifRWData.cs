using System;

namespace Starward.Codec.AVIF;

public struct avifRWData
{
	public nint Data;

	public nuint Size;

	public unsafe Span<byte> AsSpan()
	{
		return new Span<byte>((void*)Data, (int)Size);
	}
}
