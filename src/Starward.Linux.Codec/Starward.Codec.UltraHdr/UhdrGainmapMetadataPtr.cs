using System;
using System.Runtime.InteropServices;

namespace Starward.Codec.UltraHdr;

public struct UhdrGainmapMetadataPtr
{
	private nint _ptr;

	public bool IsNull => _ptr == IntPtr.Zero;

	public UhdrGainmapMetadata ToGainmapMetadata()
	{
		if (IsNull)
		{
			throw new InvalidOperationException("Pointer is null. Cannot convert to UhdrGainmapMetadata.");
		}
		return Marshal.PtrToStructure<UhdrGainmapMetadata>(_ptr);
	}
}
