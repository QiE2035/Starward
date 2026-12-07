namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Function type for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutCallback,System.IntPtr)" />.
/// <para>
/// The callback may be called simultaneously by different threads when using a
/// threaded parallel runner, on different pixels.
/// </para>
/// </summary>
/// <param name="opaque">optional user data, as given to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutCallback,System.IntPtr)" />.</param>
/// <param name="x">horizontal position of leftmost pixel of the pixel data.</param>
/// <param name="y">vertical position of the pixel data.</param>
/// <param name="num_pixels">amount of pixels included in the pixel data, horizontally.
/// This is not the same as xsize of the full image, it may be smaller.</param>
/// <param name="pixels">pixel data as a horizontal stripe, in the format passed to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutCallback,System.IntPtr)" />. The memory is not owned by the user, and
/// is only valid during the time the callback is running.</param>
public unsafe delegate void JxlImageOutCallback(void* opaque, nuint x, nuint y, nuint num_pixels, void* pixels);
