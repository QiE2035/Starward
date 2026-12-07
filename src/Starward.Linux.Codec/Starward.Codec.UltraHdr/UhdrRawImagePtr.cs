using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.UltraHdr;

public struct UhdrRawImagePtr
{
	private nint _ptr;

	public bool IsNull => _ptr == IntPtr.Zero;

	public UhdrRawImage ToRawImage()
	{
		if (IsNull)
		{
			throw new InvalidOperationException("Pointer is null. Cannot convert to UhdrRawImage.");
		}
		return Marshal.PtrToStructure<UhdrRawImage>(_ptr);
	}
}
