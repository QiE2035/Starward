using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.AVIF;

public record struct CString
{
	private readonly nint _ptr;

	public int Length
	{
		get
		{
			if (_ptr != IntPtr.Zero)
			{
				return GetLength();
			}
			return 0;
		}
	}

	public unsafe ReadOnlySpan<byte> AsSpan()
	{
		if (_ptr != IntPtr.Zero)
		{
			return MemoryMarshal.CreateReadOnlySpanFromNullTerminated((byte*)_ptr);
		}
		return ReadOnlySpan<byte>.Empty;
	}

	public override string ToString()
	{
		return Marshal.PtrToStringAnsi(_ptr) ?? string.Empty;
	}

	private unsafe int GetLength()
	{
		if (_ptr == IntPtr.Zero)
		{
			return 0;
		}
		int i;
		for (i = 0; i < int.MaxValue && *(byte*)(_ptr + i) != 0; i++)
		{
		}
		return i;
	}
}
