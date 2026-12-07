namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Initialization callback for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetMultithreadedImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutInitCallback,Starward.Codec.JpegXL.Decode.JxlImageOutRunCallback,Starward.Codec.JpegXL.Decode.JxlImageOutDestroyCallback,System.IntPtr)" />.
/// </summary>
/// <param name="init_opaque">optional user data, as given to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetMultithreadedImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutInitCallback,Starward.Codec.JpegXL.Decode.JxlImageOutRunCallback,Starward.Codec.JpegXL.Decode.JxlImageOutDestroyCallback,System.IntPtr)" />.</param>
/// <param name="num_threads">maximum number of threads that will call the `run`
/// callback concurrently.</param>
/// <param name="num_pixels_per_thread">maximum number of pixels that will be passed in
/// one call to `run`.</param>
/// <returns>a pointer to data that will be passed to the `run` callback, or
/// <see langword="null" /> if initialization failed.</returns>
public unsafe delegate void* JxlImageOutInitCallback(void* init_opaque, nuint num_threads, nuint num_pixels_per_thread);
