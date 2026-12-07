using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.UltraHdr;

public struct UhdrMemoryBlockPtr
{
	private nint _ptr;

	public bool IsNull => _ptr == IntPtr.Zero;

	public UhdrMemoryBlock ToMemoryBlock()
	{
		if (IsNull)
		{
			throw new InvalidOperationException("Pointer is null. Cannot convert to UhdrMemoryBlock.");
		}
		return Marshal.PtrToStructure<UhdrMemoryBlock>(_ptr);
	}
}
