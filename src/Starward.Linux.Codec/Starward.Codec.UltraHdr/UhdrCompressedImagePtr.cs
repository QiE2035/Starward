using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.UltraHdr;

public struct UhdrCompressedImagePtr
{
	private nint _ptr;

	public bool IsNull => _ptr == IntPtr.Zero;

	public UhdrCompressedImage ToCompressedImage()
	{
		if (IsNull)
		{
			throw new InvalidOperationException("Pointer is null. Cannot convert to UhdrCompressedImage.");
		}
		return Marshal.PtrToStructure<UhdrCompressedImage>(_ptr);
	}
}
