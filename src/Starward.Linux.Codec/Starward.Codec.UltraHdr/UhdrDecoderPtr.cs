namespace Starward.Codec.UltraHdr;

public struct UhdrDecoderPtr
{
	private nint _ptr;

	public static implicit operator nint(UhdrDecoderPtr ptr)
	{
		return ptr._ptr;
	}

	public static implicit operator UhdrDecoderPtr(nint ptr)
	{
		return new UhdrDecoderPtr
		{
			_ptr = ptr
		};
	}
}
