using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Codec;

[InlineArray(16)]
public struct FixedArray16<T> where T : struct
{
	private T _value0;

	public FixedArray16(T value)
	{
		this = default;
		Span<T> span = MemoryMarshal.CreateSpan(ref _value0, 16);
		for (int i = 0; i < span.Length; i++)
		{
			span[i] = value;
		}
	}
}
