using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.PNG;

public struct PnggAMAChunk
{
	private uint _gamma;

	public float Gamma
	{
		get
		{
			return AsSpan().ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan().WriteUInt32BigEndianFloat(value);
		}
	}

	private Span<byte> AsSpan()
	{
		return MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref _gamma, 1));
	}
}
