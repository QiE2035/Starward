namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// Opaque structure that holds the JPEG XL encoder.
/// <para>Allocated and initialized with <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCreate(Starward.Codec.JpegXL.Encode.JxlMemoryManagerPtr)" />.</para>
/// <para>Cleaned up and deallocated with <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderDestroy(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" />.</para>
/// </summary>
public struct JxlEncoderPtr
{
	private nint _ptr;

	/// <summary>
	/// Converts a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> to an <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="handle">The pointer to convert.</param>
	public static implicit operator nint(JxlEncoderPtr handle)
	{
		return handle._ptr;
	}

	/// <summary>
	/// Converts an <see cref="T:System.IntPtr" /> to a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" />.
	/// </summary>
	/// <param name="ptr">The pointer to convert.</param>
	public static implicit operator JxlEncoderPtr(nint ptr)
	{
		return new JxlEncoderPtr
		{
			_ptr = ptr
		};
	}
}
