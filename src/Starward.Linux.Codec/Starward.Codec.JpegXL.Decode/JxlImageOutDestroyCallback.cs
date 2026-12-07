namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Destruction callback for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetMultithreadedImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutInitCallback,Starward.Codec.JpegXL.Decode.JxlImageOutRunCallback,Starward.Codec.JpegXL.Decode.JxlImageOutDestroyCallback,System.IntPtr)" />,
/// called after all invocations of the `run` callback to perform any
/// appropriate clean-up of the `run_opaque` data returned by `init`.
/// </summary>
/// <param name="run_opaque">user data returned by the `init` callback.</param>
public unsafe delegate void JxlImageOutDestroyCallback(void* run_opaque);
