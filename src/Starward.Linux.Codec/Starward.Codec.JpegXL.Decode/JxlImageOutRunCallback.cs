namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Worker callback for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetMultithreadedImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutInitCallback,Starward.Codec.JpegXL.Decode.JxlImageOutRunCallback,Starward.Codec.JpegXL.Decode.JxlImageOutDestroyCallback,System.IntPtr)" />.
/// </summary>
/// <param name="run_opaque">user data returned by the `init` callback.</param>
/// <param name="thread_id">number in `[0, num_threads)` identifying the thread of the
/// current invocation of the callback.</param>
/// <param name="x">horizontal position of the first (leftmost) pixel of the pixel data.</param>
/// <param name="y">vertical position of the pixel data.</param>
/// <param name="num_pixels">number of pixels in the pixel data. May be less than the
/// full xsize of the image, and will be at most equal to the `num_pixels_per_thread` that was passed to `init`.</param>
/// <param name="pixels">pixel data as a horizontal stripe, in the format passed to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetMultithreadedImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutInitCallback,Starward.Codec.JpegXL.Decode.JxlImageOutRunCallback,Starward.Codec.JpegXL.Decode.JxlImageOutDestroyCallback,System.IntPtr)" />. The data pointed to
/// remains owned by the caller and is only guaranteed to outlive the current
/// callback invocation.</param>
public unsafe delegate void JxlImageOutRunCallback(void* run_opaque, nuint thread_id, nuint x, nuint y, nuint num_pixels, void* pixels);
