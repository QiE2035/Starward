namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// Memory Manager struct.
/// These functions, when provided by the caller, will be used to handle memory allocations.
/// </summary>
public struct JxlMemoryManagerPtr
{
	private nint _ptr;

	/// <summary>
	///
	/// </summary>
	/// <param name="ptr">The JxlMemoryManager instance.</param>
	public static implicit operator nint(JxlMemoryManagerPtr ptr)
	{
		return ptr._ptr;
	}

	/// <summary>
	///
	/// </summary>
	/// <param name="ptr">The IntPtr instance.</param>
	public static implicit operator JxlMemoryManagerPtr(nint ptr)
	{
		return new JxlMemoryManagerPtr
		{
			_ptr = ptr
		};
	}
}
