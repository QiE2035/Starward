using System;

namespace Starward.Codec.UltraHdr;

/// <summary>
/// Buffer Descriptor
/// </summary>
public struct UhdrMemoryBlock
{
	/// <summary>
	/// Pointer to a block of data to decode
	/// </summary>
	public nint Data;

	/// <summary>
	/// size of the data buffer
	/// </summary>
	public ulong DataSize;

	/// <summary>
	/// maximum size of the data buffer
	/// </summary>
	public ulong Capacity;

	public unsafe ReadOnlySpan<byte> AsSpan()
	{
		if (Data == IntPtr.Zero || DataSize == 0L)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>((void*)Data, (int)DataSize);
	}
}
