using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Codec.PNG;

[InlineArray(32)]
public struct PngcHRMChunk
{
	private byte _value0;

	public float WhitePointX
	{
		get
		{
			return AsSpan(0, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(0, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float WhitePointY
	{
		get
		{
			return AsSpan(4, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(4, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float RedX
	{
		get
		{
			return AsSpan(8, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(8, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float RedY
	{
		get
		{
			return AsSpan(12, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(12, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float GreenX
	{
		get
		{
			return AsSpan(16, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(16, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float GreenY
	{
		get
		{
			return AsSpan(20, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(20, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float BlueX
	{
		get
		{
			return AsSpan(24, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(24, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public float BlueY
	{
		get
		{
			return AsSpan(28, 4).ToUInt32BigEndianFloat();
		}
		set
		{
			AsSpan(28, 4).WriteUInt32BigEndianFloat(value);
		}
	}

	public Span<byte> AsSpan()
	{
		return MemoryMarshal.CreateSpan(ref _value0, 32);
	}

	public Span<byte> AsSpan(int start, int length)
	{
		return AsSpan().Slice(start, length);
	}
}
