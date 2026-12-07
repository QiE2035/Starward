using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Codec.AVIF;

[InlineArray(256)]
public struct avifDiagnostics
{
	private byte _element0;

	public unsafe override string ToString()
	{
		return Marshal.PtrToStringAnsi((nint)Unsafe.AsPointer(in _element0)) ?? string.Empty;
	}

	public ReadOnlySpan<byte> AsSpan()
	{
		return MemoryMarshal.CreateReadOnlySpan(in _element0, 256);
	}
}
