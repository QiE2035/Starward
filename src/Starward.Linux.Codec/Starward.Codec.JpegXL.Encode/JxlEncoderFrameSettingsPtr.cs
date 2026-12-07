namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// An opaque pointer to the JxlEncoderFrameSettings object.
/// <para>Settings and metadata for a single image frame. This includes encoder options for a frame such as compression quality and speed.</para>
/// <para>Allocated and initialized with <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderFrameSettingsCreate(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr)" />.</para>
/// </summary>
public struct JxlEncoderFrameSettingsPtr
{
	private nint _ptr;

	/// <summary>
	/// Converts a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" /> to an <see cref="T:System.IntPtr" />.
	/// </summary>
	/// <param name="ptr">The pointer to convert.</param>
	public static implicit operator nint(JxlEncoderFrameSettingsPtr ptr)
	{
		return ptr._ptr;
	}

	/// <summary>
	/// Converts an <see cref="T:System.IntPtr" /> to a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" />.
	/// </summary>
	/// <param name="ptr">The pointer to convert.</param>
	public static implicit operator JxlEncoderFrameSettingsPtr(nint ptr)
	{
		return new JxlEncoderFrameSettingsPtr
		{
			_ptr = ptr
		};
	}
}
