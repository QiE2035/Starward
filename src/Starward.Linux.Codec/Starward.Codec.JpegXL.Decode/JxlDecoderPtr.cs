namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Opaque structure that holds the JPEG XL decoder.
/// Allocated and initialized with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderCreate(Starward.Codec.JpegXL.Encode.JxlMemoryManagerPtr)" />.
/// Cleaned up and deallocated with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderDestroy(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />.
/// </summary>
public struct JxlDecoderPtr
{
	private nint _ptr;

	/// <summary>
	/// Casts a <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" /> to an <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="handle"></param>
	public static implicit operator nint(JxlDecoderPtr handle)
	{
		return handle._ptr;
	}

	/// <summary>
	/// Casts an <see cref="T:System.IntPtr" /> to a <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" />.
	/// </summary>
	/// <param name="ptr"></param>
	public static implicit operator JxlDecoderPtr(nint ptr)
	{
		return new JxlDecoderPtr
		{
			_ptr = ptr
		};
	}
}
