namespace Starward.Codec.UltraHdr;

public struct UhdrEncoderPtr
{
	private nint _ptr;

	public static implicit operator nint(UhdrEncoderPtr ptr)
	{
		return ptr._ptr;
	}

	public static implicit operator UhdrEncoderPtr(nint ptr)
	{
		return new UhdrEncoderPtr
		{
			_ptr = ptr
		};
	}
}
