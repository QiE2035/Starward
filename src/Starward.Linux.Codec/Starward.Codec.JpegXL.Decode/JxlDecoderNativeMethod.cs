using System;
using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Starward.Codec.JpegXL.CMS;
using Starward.Codec.JpegXL.CodeStream;
using Starward.Codec.JpegXL.Encode;

namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// Decoding API for JPEG XL.
/// </summary>
public static class JxlDecoderNativeMethod
{
	private const string LibraryName = "jxl";

	/// <summary>
	/// Decoder library version.
	/// </summary>
	/// <returns>the decoder library version as an integer:
	/// MAJOR_VERSION * 1000000 + MINOR_VERSION * 1000 + PATCH_VERSION. For example,
	/// version 1.2.3 would return 1002003.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern uint JxlDecoderVersion();

	/// <summary>
	/// JPEG XL signature identification.
	/// <para>Checks if the passed buffer contains a valid JPEG XL signature. The passed <paramref name="buffer" /> of size
	/// <paramref name="size" /> doesn't need to be a full image, only the beginning of the file.</para>
	/// </summary>
	/// <param name="buffer"></param>
	/// <param name="size"></param>
	/// <returns>a flag indicating if a JPEG XL signature was found and what type.
	/// <list type="bullet">
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlSignature.NotEnoughBytes" /> if not enough bytes were passed to
	/// determine if a valid signature is there.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlSignature.Invalid" /> if no valid signature found for JPEG XL decoding.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlSignature.CodeStream" /> if a valid JPEG XL codestream signature was
	/// found.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlSignature.Container" /> if a valid JPEG XL container signature was found.</description></item>
	/// </list>
	/// </returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlSignature JxlSignatureCheck(nint buffer, nuint size);

	/// <summary>
	/// Creates an instance of <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" /> and initializes it.
	/// <para><paramref name="memoryManager" /> will be used for all the library dynamic allocations made
	/// from this instance. The parameter may be <see langword="default" />, in which case the default
	/// allocator will be used. See jxl/memory_manager.h for details.</para>
	/// </summary>
	/// <param name="memoryManager">custom allocator function. It may be <see langword="default" />. The memory
	/// manager will be copied internally.</param>
	/// <returns>
	/// <para><c>NULL</c> if the instance can not be allocated or initialized</para>
	/// <para>pointer to initialized <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" /> otherwise</para>
	/// </returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderPtr JxlDecoderCreate(JxlMemoryManagerPtr memoryManager = default(JxlMemoryManagerPtr));

	/// <summary>
	/// Re-initializes a <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" /> instance, so it can be re-used for decoding
	/// another image. All state and settings are reset as if the object was
	/// newly created with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderCreate(Starward.Codec.JpegXL.Encode.JxlMemoryManagerPtr)" />, but the memory manager is kept.
	/// </summary>
	/// <param name="dec">instance to be re-initialized.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlDecoderReset(JxlDecoderPtr dec);

	/// <summary>
	/// Deinitializes and frees <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderPtr" /> instance.
	/// </summary>
	/// <param name="dec">instance to be cleaned up and deallocated.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlDecoderDestroy(JxlDecoderPtr dec);

	/// <summary>
	/// Rewinds decoder to the beginning. The same input must be given again from
	/// the beginning of the file and the decoder will emit events from the beginning
	/// again. When rewinding (as opposed to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReset(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />), the decoder can
	/// keep state about the image, which it can use to skip to a requested frame
	/// more efficiently with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSkipFrames(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.UIntPtr)" />. Settings such as parallel
	/// runner or subscribed events are kept. After rewind, <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSubscribeEvents(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlDecoderStatus)" /> 
	/// can be used again, and it is feasible to leave out
	/// events that were already handled before, such as <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.BasicInfo" />
	/// and <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.ColorEncoding" />, since they will provide the same information
	/// as before.
	/// The difference to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReset(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is that some state is kept, namely
	/// settings set by a call to
	/// <list type="bullet">
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCoalescing(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetDesiredIntensityTarget(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Single)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetDecompressBoxes(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetKeepOrientation(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetUnpremultiplyAlpha(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetParallelRunner(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.IntPtr)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetRenderSpotcolors(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /></description></item>
	/// <item><description><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSubscribeEvents(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlDecoderStatus)" /></description></item>
	/// </list>
	/// </summary>
	/// <param name="dec">decoder object</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlDecoderRewind(JxlDecoderPtr dec);

	/// <summary>
	/// Makes the decoder skip the next `amount` frames. It still needs to process
	/// the input, but will not output the frame events. It can be more efficient
	/// when skipping frames, and even more so when using this after <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderRewind(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />. 
	/// If the decoder is already processing a frame (could
	/// have emitted <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> but not yet <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FullImage" />), it
	/// starts skipping from the next frame. If the amount is larger than the amount
	/// of frames remaining in the image, all remaining frames are skipped. Calling
	/// this function multiple times adds the amount to skip to the already existing
	/// amount.
	/// <para>A frame here is defined as a frame that without skipping emits events such
	/// as <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> and <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FullImage" />, frames that are internal
	/// to the file format but are not rendered as part of an animation, or are not
	/// the final still frame of a still image, are not counted.</para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="amount">the amount of frames to skip</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlDecoderSkipFrames(JxlDecoderPtr dec, nuint amount);

	/// <summary>
	/// Skips processing the current frame. Can be called after frame processing
	/// already started, signaled by a <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedImageOutBuffer" /> event,
	/// but before the corresponding <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FullImage" /> event. The next signaled
	/// event will be another <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" />, or <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if there
	/// are no more frames. If pixel data is required from the already processed part
	/// of the frame, <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> must be called before this.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if there is a frame to skip, and 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if the function was not called during frame processing.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSkipCurrentFrame(JxlDecoderPtr dec);

	/// <summary>
	/// Set the parallel runner for multithreading. May only be set before starting
	/// decoding.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="parallel_runner">function pointer to runner for multithreading. It may
	/// be <c>NULL</c> to use the default, single-threaded, runner. A multithreaded
	/// runner should be set to reach fast performance.</param>
	/// <param name="parallel_runner_opaque">opaque pointer for parallel_runner, <see cref="T:Starward.Codec.JpegXL.ParallelRunner.JxlThreadParallelRunnerPtr" /> or <see cref="T:Starward.Codec.JpegXL.ParallelRunner.JxlResizableParallelRunnerPtr" />.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the runner was set, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" />
	/// otherwise (the previous runner remains set).</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetParallelRunner(JxlDecoderPtr dec, nint parallel_runner, nint parallel_runner_opaque);

	/// <summary>
	/// Returns a hint indicating how many more bytes the decoder is expected to
	/// need to make <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetBasicInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CodeStream.JxlBasicInfo@)" /> available after the next <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> call. 
	/// This is a suggested large enough value for
	/// the amount of bytes to provide in the next <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" /> call, but
	/// it is not guaranteed to be an upper bound nor a lower bound. This number does
	/// not include bytes that have already been released from the input. Can be used
	/// before the first <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> call, and is correct the first
	/// time in most cases. If not, <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSizeHintBasicInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> can be called
	/// again to get an updated hint.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>
	/// <para>the size hint in bytes if the basic info is not yet fully decoded.</para>
	/// <para>0 when the basic info is already available.</para>
	/// </returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern nuint JxlDecoderSizeHintBasicInfo(JxlDecoderPtr dec);

	/// <summary>
	/// Select for which informative events, i.e. <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.BasicInfo" />, etc., the
	/// decoder should return with a status. It is not required to subscribe to any
	/// events, data can still be requested from the decoder as soon as it available.
	/// By default, the decoder is subscribed to no events (events_wanted == 0), and
	/// the decoder will then only return when it cannot continue because it needs
	/// more input data or more output buffer. This function may only be be called
	/// before using <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="events_wanted">bitfield of desired events.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if no error, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSubscribeEvents(JxlDecoderPtr dec, JxlDecoderStatus events_wanted);

	/// <summary>
	/// Enables or disables preserving of as-in-bitstream pixeldata
	/// orientation. Some images are encoded with an Orientation tag
	/// indicating that the decoder must perform a rotation and/or
	/// mirroring to the encoded image data.
	/// <list type="bullet">
	/// <item><description>If skip_reorientation is <see langword="false" /> (the default): the decoder
	/// will apply the transformation from the orientation setting, hence
	/// rendering the image according to its specified intent. When
	/// producing a <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />, the decoder will always set the
	/// orientation field to <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlOrientation.Identity" /> (matching the returned
	/// pixel data) and also align xsize and ysize so that they correspond
	/// to the width and the height of the returned pixel data.</description></item>
	/// <item><description>If skip_reorientation is <see langword="true" />: the decoder will skip
	/// applying the transformation from the orientation setting, returning
	/// the image in the as-in-bitstream pixeldata orientation.
	/// This may be faster to decode since the decoder doesn't have to apply the
	/// transformation, but can cause wrong display of the image if the
	/// orientation tag is not correctly taken into account by the user.</description></item>
	/// </list>
	/// By default, this option is disabled, and the returned pixel data is
	/// re-oriented according to the image's Orientation setting.
	/// <para>This function must be called at the beginning, before decoding is performed.</para>
	/// </summary>
	/// <seealso cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />
	/// <seealso cref="T:Starward.Codec.JpegXL.CodeStream.JxlOrientation" />
	/// <param name="dec">decoder object</param>
	/// <param name="skip_reorientation"><see langword="true" /> to enable, <see langword="false" /> to disable.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if no error, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlDecoderStatus JxlDecoderSetKeepOrientation(JxlDecoderPtr dec, [MarshalAs(UnmanagedType.Bool)] bool skip_reorientation)
	{
		int _skip_reorientation_native = (skip_reorientation ? 1 : 0);
		return __PInvoke(dec, _skip_reorientation_native);
		[DllImport("jxl", EntryPoint = "JxlDecoderSetKeepOrientation", ExactSpelling = true)]
		static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, int __skip_reorientation_native);
	}

	/// <summary>
	/// Enables or disables preserving of associated alpha channels. If
	/// unpremul_alpha is set to <see langword="false" /> then for associated alpha channel,
	/// the pixel data is returned with premultiplied colors. If it is set to 
	/// <see langword="true" />, The colors will be unpremultiplied based on the alpha channel. This
	/// function has no effect if the image does not have an associated alpha
	/// channel.
	/// <para>By default, this option is disabled, and the returned pixel data "as is".</para>
	/// <para>This function must be called at the beginning, before decoding is performed.</para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="unpremul_alpha"><see langword="true" /> to enable, <see langword="false" /> to disable.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if no error, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlDecoderStatus JxlDecoderSetUnpremultiplyAlpha(JxlDecoderPtr dec, [MarshalAs(UnmanagedType.Bool)] bool unpremul_alpha)
	{
		int _unpremul_alpha_native = (unpremul_alpha ? 1 : 0);
		return __PInvoke(dec, _unpremul_alpha_native);
		[DllImport("jxl", EntryPoint = "JxlDecoderSetUnpremultiplyAlpha", ExactSpelling = true)]
		static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, int __unpremul_alpha_native);
	}

	/// <summary>
	/// Enables or disables rendering spot colors. By default, spot colors
	/// are rendered, which is OK for viewing the decoded image. If render_spotcolors
	/// is <see langword="false" />, then spot colors are not rendered, and have to be
	/// retrieved separately using <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetExtraChannelBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr,System.UInt32)" />. This is
	/// useful for e.g. printing applications.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="render_spotcolors"><see langword="true" /> to enable (default), <see langword="false" /> to disable.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if no error, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlDecoderStatus JxlDecoderSetRenderSpotcolors(JxlDecoderPtr dec, [MarshalAs(UnmanagedType.Bool)] bool render_spotcolors)
	{
		int _render_spotcolors_native = (render_spotcolors ? 1 : 0);
		return __PInvoke(dec, _render_spotcolors_native);
		[DllImport("jxl", EntryPoint = "JxlDecoderSetRenderSpotcolors", ExactSpelling = true)]
		static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, int __render_spotcolors_native);
	}

	/// <summary>
	/// Enables or disables coalescing of zero-duration frames. By default, frames
	/// are returned with coalescing enabled, i.e. all frames have the image
	/// dimensions, and are blended if needed. When coalescing is disabled, frames
	/// can have arbitrary dimensions, a non-zero crop offset, and blending is not
	/// performed. For display, coalescing is recommended. For loading a multi-layer
	/// still image as separate layers (as opposed to the merged image), coalescing
	/// has to be disabled.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="coalescing"><see langword="true" /> to enable coalescing (default), <see langword="false" /> to
	/// disable it.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if no error, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlDecoderStatus JxlDecoderSetCoalescing(JxlDecoderPtr dec, [MarshalAs(UnmanagedType.Bool)] bool coalescing)
	{
		int _coalescing_native = (coalescing ? 1 : 0);
		return __PInvoke(dec, _coalescing_native);
		[DllImport("jxl", EntryPoint = "JxlDecoderSetCoalescing", ExactSpelling = true)]
		static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, int __coalescing_native);
	}

	/// <summary>
	/// Decodes JPEG XL file using the available bytes. Requires input has been
	/// set with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />. After <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, input
	/// can optionally be released with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> and then set
	/// again to next bytes in the stream. <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> returns how
	/// many bytes are not yet processed, before a next call to 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> all unprocessed bytes must be provided again (the
	/// address need not match, but the contents must), and more bytes may be
	/// concatenated after the unprocessed bytes.
	/// <para>The returned status indicates whether the decoder needs more input bytes, or
	/// more output buffer for a certain type of output data. No matter what the
	/// returned status is (other than <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" />), new information, such
	/// as <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetBasicInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CodeStream.JxlBasicInfo@)" />, may have become available after this call.
	/// When the return value is not <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> or <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" />, the
	/// decoding requires more <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> calls to continue.</para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>
	/// <list type="bullet">
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> when decoding finished and all events handled.
	/// If you still have more unprocessed input data anyway, then you can still
	/// continue by using <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" /> and calling 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> again, similar to handling 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" />. <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> can occur instead of 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> when, for example, the input data ended right at
	/// the boundary of a box of the container format, all essential codestream
	/// boxes were already decoded, but extra metadata boxes are still present in
	/// the next data. <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> cannot return success if all
	/// codestream boxes have not been seen yet.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> when decoding failed, e.g. invalid codestream.
	/// TODO(lode): document the input data mechanism</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> when more input data is necessary.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.BasicInfo" /> when basic info such as image dimensions is
	/// available and this informative event is subscribed to.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.ColorEncoding" /> when color profile information is
	/// available and this informative event is subscribed to.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.PreviewImage" /> when preview pixel information is
	/// available and output in the preview buffer.</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FullImage" /> when all pixel information at highest detail
	/// is available and has been output in the pixel buffer.</description></item>
	/// </list>
	/// </returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderProcessInput(JxlDecoderPtr dec);

	/// <summary>
	/// Sets input data for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />. The data is owned by the
	/// caller and may be used by the decoder until <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is
	/// called or the decoder is destroyed or reset so must be kept alive until then.
	/// Cannot be called if <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" /> was already called and 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was not yet called, and cannot be called after 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderCloseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> indicating the end of input was called.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="data">pointer to next bytes to read from</param>
	/// <param name="size">amount of bytes available starting from data</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if input was already set without releasing or 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderCloseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was already called, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetInput(JxlDecoderPtr dec, nint data, nuint size);

	/// <summary>
	/// Releases input which was provided with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />. Between 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> and <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, the user may not
	/// alter the data in the buffer. Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is required
	/// whenever any input is already set and new input needs to be added with 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, but is not required before <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderDestroy(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> or 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReset(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />. Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> when no input is set is
	/// not an error and returns `0`.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>The amount of bytes the decoder has not yet processed that are still
	/// remaining in the data set by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, or `0` if no input
	/// is set or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was already called. For a next call to
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, the buffer must start with these unprocessed
	/// bytes. From this value it is possible to infer the position of certain JPEG
	/// XL codestream elements (e.g. end of headers, frame start/end). See the
	/// documentation of individual values of <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderStatus" /> for more
	/// information.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern nuint JxlDecoderReleaseInput(JxlDecoderPtr dec);

	/// <summary>
	/// Marks the input as finished, indicates that no more <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />
	/// will be called. This function allows the decoder to determine correctly if it
	/// should return success, need more input or error in certain cases. For
	/// backwards compatibility with a previous version of the API, using this
	/// function is optional when not using the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> event (the decoder
	/// is able to determine the end of the image frames without marking the end),
	/// but using this function is required when using <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> for getting
	/// metadata box contents. This function does not replace 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, that function should still be called if its return
	/// value is needed.
	/// <para><see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderCloseInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> should be called as soon as all known input bytes
	/// are set (e.g. at the beginning when not streaming but setting all input
	/// at once), before the final <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> calls.</para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlDecoderCloseInput(JxlDecoderPtr dec);

	/// <summary>
	/// Outputs the basic image information, such as image dimensions, bit depth and
	/// all other <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" /> fields, if available.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="info">struct to copy the information into, or <c>NULL</c> to only check
	/// whether the information is available through the return value.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" />
	/// in case of other error conditions.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetBasicInfo(JxlDecoderPtr dec, ref JxlBasicInfo info)
	{
		JxlDecoderStatus result;
		fixed (JxlBasicInfo* _info_native = &info)
		{
			result = __PInvoke(dec, _info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetBasicInfo", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlBasicInfo* __info_native);
	}

	/// <summary>
	/// Outputs information for extra channel at the given index. The index must be
	/// smaller than num_extra_channels in the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="index">index of the extra channel to query.</param>
	/// <param name="info">struct to copy the information into, or <c>NULL</c> to only check
	/// whether the information is available through the return value.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" />
	/// in case of other error conditions.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetExtraChannelInfo(JxlDecoderPtr dec, nuint index, ref JxlExtraChannelInfo info)
	{
		JxlDecoderStatus result;
		fixed (JxlExtraChannelInfo* _info_native = &info)
		{
			result = __PInvoke(dec, index, _info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetExtraChannelInfo", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, nuint __index_native, JxlExtraChannelInfo* __info_native);
	}

	/// <summary>
	/// Outputs name for extra channel at the given index in UTF-8. The index must be
	/// smaller than `num_extra_channels` in the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />. The
	/// buffer for name must have at least `name_length + 1` bytes allocated, gotten
	/// from the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlExtraChannelInfo" />.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="index">index of the extra channel to query.</param>
	/// <param name="name">buffer to copy the name into</param>
	/// <param name="size">size of the name buffer in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" />
	/// in case of other error conditions.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderGetExtraChannelName(JxlDecoderPtr dec, nuint index, nint name, nuint size);

	/// <summary>
	/// Outputs the color profile as JPEG XL encoded structured data, if available.
	/// This is an alternative to an ICC Profile, which can represent a more limited
	/// amount of color spaces, but represents them exactly through enum values.
	/// <para>It is often possible to use <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" /> as an
	/// alternative anyway. The following scenarios are possible:
	/// <list type="bullet">
	/// <item><description>The JPEG XL image has an attached ICC Profile, in that case, the encoded
	/// structured data is not available and this function will return an error
	/// status. <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" /> should be called instead.</description></item>
	/// <item><description>The JPEG XL image has an encoded structured color profile, and it
	/// represents an RGB or grayscale color space. This function will return it.
	/// You can still use <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" /> as well as an
	/// alternative if desired, though depending on which RGB color space is
	/// represented, the ICC profile may be a close approximation. It is also not
	/// always feasible to deduce from an ICC profile which named color space it
	/// exactly represents, if any, as it can represent any arbitrary space.
	/// HDR color spaces such as those using PQ and HLG are also potentially
	/// problematic, in that: while ICC profiles can encode a transfer function
	/// that happens to approximate those of PQ and HLG (HLG for only one given
	/// system gamma at a time, and necessitating a 3D LUT if gamma is to be
	/// different from `1`), they cannot (before ICCv4.4) semantically signal that
	/// this is the color space that they represent. Therefore, they will
	/// typically not actually be interpreted as representing an HDR color space.
	/// This is especially detrimental to PQ which will then be interpreted as if
	/// the maximum signal value represented SDR white instead of 10000 cd/m^2,
	/// meaning that the image will be displayed two orders of magnitude (5-7 EV)
	/// too dim.</description></item>
	/// <item><description>The JPEG XL image has an encoded structured color profile, and it
	/// indicates an unknown or xyb color space. In that case, 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" /> is not available.</description></item>
	/// </list>
	/// When rendering an image on a system where ICC-based color management is used,
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" /> should generally be used first as it will
	/// return a ready-to-use profile (with the aforementioned caveat about HDR).
	/// When knowledge about the nominal color space is desired if available, 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsEncodedProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,Starward.Codec.JpegXL.CMS.JxlColorEncoding@)" /> should be used first.</para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="target">whether to get the original color profile from the metadata
	/// or the color profile of the decoded pixels.</param>
	/// <param name="color_encoding">struct to copy the information into, or <c>NULL</c> to only
	/// check whether the information is available through the return value.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the data is available and returned, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> in
	/// case the encoded structured color profile does not exist in the
	/// codestream.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetColorAsEncodedProfile(JxlDecoderPtr dec, JxlColorProfileTarget target, ref JxlColorEncoding color_encoding)
	{
		JxlDecoderStatus result;
		fixed (JxlColorEncoding* _color_encoding_native = &color_encoding)
		{
			result = __PInvoke(dec, target, _color_encoding_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetColorAsEncodedProfile", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlColorProfileTarget __target_native, JxlColorEncoding* __color_encoding_native);
	}

	/// <summary>
	/// Outputs the size in bytes of the ICC profile returned by 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.IntPtr,System.UIntPtr)" />, if available, or indicates there is none
	/// available. In most cases, the image will have an ICC profile available, but
	/// if it does not, <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsEncodedProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,Starward.Codec.JpegXL.CMS.JxlColorEncoding@)" /> must be used instead.
	/// <para>
	/// See <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetColorAsEncodedProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,Starward.Codec.JpegXL.CMS.JxlColorEncoding@)" /> for more information. The ICC
	/// profile is either the exact ICC profile attached to the codestream metadata,
	/// or a close approximation generated from JPEG XL encoded structured data,
	/// depending of what is encoded in the codestream.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="target">whether to get the original color profile from the metadata
	/// or the color profile of the decoded pixels.</param>
	/// <param name="size">variable to output the size into, or <c>NULL</c> to only check the
	/// return status.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the ICC profile is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if the decoder has not yet received enough
	/// input data to determine whether an ICC profile is available or what its
	/// size is, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> in case the ICC profile is not available and
	/// cannot be generated.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetICCProfileSize(JxlDecoderPtr dec, JxlColorProfileTarget target, ref nuint size)
	{
		JxlDecoderStatus result;
		fixed (nuint* _size_native = &size)
		{
			result = __PInvoke(dec, target, _size_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetICCProfileSize", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlColorProfileTarget __target_native, nuint* __size_native);
	}

	/// <summary>
	/// Outputs ICC profile if available. The profile is only available if 
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetICCProfileSize(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.UIntPtr@)" /> returns success. The output buffer must have
	/// at least as many bytes as given by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetICCProfileSize(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.Decode.JxlColorProfileTarget,System.UIntPtr@)" />.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="target">whether to get the original color profile from the metadata
	/// or the color profile of the decoded pixels.</param>
	/// <param name="icc_profile">buffer to copy the ICC profile into</param>
	/// <param name="size">size of the icc_profile buffer in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the profile was successfully returned,
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if the profile doesn't exist or the output size is not
	/// large enough.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderGetColorAsICCProfile(JxlDecoderPtr dec, JxlColorProfileTarget target, nint icc_profile, nuint size);

	/// <summary>
	/// Sets the desired output color profile of the decoded image by calling
	/// <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetOutputColorProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@,System.IntPtr,System.UIntPtr)" />, passing on <paramref name="color_encoding" /> and
	/// setting <c>icc_data</c> to <see langword="null" />. See <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetOutputColorProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@,System.IntPtr,System.UIntPtr)" /> for
	/// details.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="color_encoding">the default color encoding to set</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the preference was set successfully, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetPreferredColorProfile(JxlDecoderPtr dec, in JxlColorEncoding color_encoding)
	{
		JxlDecoderStatus result;
		fixed (JxlColorEncoding* _color_encoding_native = &color_encoding)
		{
			result = __PInvoke(dec, _color_encoding_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetPreferredColorProfile", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlColorEncoding* __color_encoding_native);
	}

	/// <summary>
	/// Requests that the decoder perform tone mapping to the peak display luminance
	/// passed as <paramref name="desired_intensity_target" />, if appropriate.
	/// <para>
	/// This is provided for convenience and the exact tone mapping that is
	/// performed is not meant to be considered authoritative in any way. It may
	/// change from version to version.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="desired_intensity_target">the intended target peak luminance</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the preference was set successfully, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetDesiredIntensityTarget(JxlDecoderPtr dec, float desired_intensity_target);

	/// <summary>
	/// Sets the desired output color profile of the decoded image either from a
	/// color encoding or an ICC profile. Valid calls of this function have either <paramref name="color_encoding" /> or <paramref name="icc_data" /> set to <see langword="null" /> and <paramref name="icc_size" /> must be `0` if and
	/// only if <paramref name="icc_data" /> is <see langword="null" />.
	/// <para>
	/// Depending on whether a color management system (CMS) has been set the
	/// behavior is as follows:
	/// </para>
	/// <para>
	/// If a color management system (CMS) has been set with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCms(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlCmsInterface)" />,
	/// and the CMS supports output to the desired color encoding or ICC profile,
	/// then it will provide the output in that color encoding or ICC profile. If the
	/// desired color encoding or the ICC is not supported, then an error will be
	/// returned.
	/// </para>
	/// <para>
	/// If no CMS has been set with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCms(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlCmsInterface)" />, there are two cases:
	/// </para>
	/// <para>
	/// (1) Calling this function with a color encoding will convert XYB images to
	/// the desired color encoding. In this case, if the requested color encoding has
	/// a narrower gamut, or the white points differ, then the resulting image can
	/// have significant color distortion. Non-XYB images will not be converted to
	/// the desired color space.
	/// </para>
	/// <para>
	/// (2) Calling this function with an ICC profile will result in an error.
	/// </para>
	/// <para>
	/// If called with an ICC profile (after a call to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCms(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlCmsInterface)" />), the
	/// ICC profile has to be a valid RGB or grayscale color profile.
	/// </para>
	/// <para>
	/// Can only be set after the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.ColorEncoding" /> event occurred and
	/// before any other event occurred, and should be used before getting
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlColorProfileTarget.Data" />.
	/// </para>
	/// <para>
	/// This function must not be called before <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCms(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlCmsInterface)" />.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="color_encoding">the output color encoding</param>
	/// <param name="icc_data">bytes of the icc profile</param>
	/// <param name="icc_size">size of the icc profile in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the color profile was set successfully, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetOutputColorProfile(JxlDecoderPtr dec, in JxlColorEncoding color_encoding, nint icc_data, nuint icc_size)
	{
		JxlDecoderStatus result;
		fixed (JxlColorEncoding* _color_encoding_native = &color_encoding)
		{
			result = __PInvoke(dec, _color_encoding_native, icc_data, icc_size);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetOutputColorProfile", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlColorEncoding* __color_encoding_native, nint __icc_data_native, nuint __icc_size_native);
	}

	/// <summary>
	/// Sets the color management system (CMS) that will be used for color
	/// conversion (if applicable) during decoding. May only be set before starting
	/// decoding and must not be called after <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetOutputColorProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@,System.IntPtr,System.UIntPtr)" />.
	/// <para>
	/// See <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetOutputColorProfile(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@,System.IntPtr,System.UIntPtr)" /> for how color conversions are done
	/// depending on whether or not a CMS has been set with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetCms(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.CMS.JxlCmsInterface)" />.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object.</param>
	/// <param name="cms">structure representing a CMS implementation. See <see cref="T:Starward.Codec.JpegXL.CMS.JxlCmsInterface" /> for more details.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetCms(JxlDecoderPtr dec, JxlCmsInterface cms);

	/// <summary>
	/// Returns the minimum size in bytes of the preview image output pixel buffer
	/// for the given format. This is the buffer for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetPreviewOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />. Requires the preview header information is
	/// available in the decoder.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of pixels</param>
	/// <param name="size">output value, buffer size in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// information not available yet.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderPreviewOutBufferSize(JxlDecoderPtr dec, in JxlPixelFormat format, ref nuint size)
	{
		JxlDecoderStatus result;
		fixed (nuint* _size_native = &size)
		{
			fixed (JxlPixelFormat* _format_native = &format)
			{
				result = __PInvoke(dec, _format_native, _size_native);
			}
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderPreviewOutBufferSize", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nuint* __size_native);
	}

	/// <summary>
	/// Sets the buffer to write the low-resolution preview image
	/// to. The size of the buffer must be at least as large as given by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderPreviewOutBufferSize(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.UIntPtr@)" />. The buffer follows the format described
	/// by <see cref="T:Starward.Codec.JpegXL.JxlPixelFormat" />. The preview image dimensions are given by the
	/// JxlPreviewHeader. The buffer is owned by the caller.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of pixels. Object owned by user and its contents are
	/// copied internally.</param>
	/// <param name="buffer">buffer type to output the pixel data to</param>
	/// <param name="size">size of buffer in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// size too small.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetPreviewOutBuffer(JxlDecoderPtr dec, in JxlPixelFormat format, nint buffer, nuint size)
	{
		JxlDecoderStatus result;
		fixed (JxlPixelFormat* _format_native = &format)
		{
			result = __PInvoke(dec, _format_native, buffer, size);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetPreviewOutBuffer", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nint __buffer_native, nuint __size_native);
	}

	/// <summary>
	/// Outputs the information from the frame, such as duration when have_animation.
	/// This function can be called when <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> occurred for the current
	/// frame, even when have_animation in the JxlBasicInfo is <see langword="false" />.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="header">struct to copy the information into, or <see langword="null" /> to only check
	/// whether the information is available through the return value.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> in
	/// case of other error conditions.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetFrameHeader(JxlDecoderPtr dec, ref JxlFrameHeader header)
	{
		JxlDecoderStatus result;
		fixed (JxlFrameHeader* _header_native = &header)
		{
			result = __PInvoke(dec, _header_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetFrameHeader", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlFrameHeader* __header_native);
	}

	/// <summary>
	/// Outputs name for the current frame. The buffer for name must have at least
	/// `name_length + 1` bytes allocated, gotten from the associated JxlFrameHeader.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="name">buffer to copy the name into</param>
	/// <param name="size">size of the name buffer in bytes, including zero termination
	/// character, so this must be at least <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlFrameHeader.NameLength" /> + 1.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, 
	/// <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" /> if not yet available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> in
	/// case of other error conditions.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderGetFrameName(JxlDecoderPtr dec, nint name, nuint size);

	/// <summary>
	/// Outputs the blend information for the current frame for a specific extra
	/// channel. This function can be called once the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> event occurred
	/// for the current frame, even if the `have_animation` field in the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" /> is <see langword="false" />. This information is only useful if coalescing
	/// is disabled; otherwise the decoder will have performed blending already.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="index">the index of the extra channel</param>
	/// <param name="blend_info">struct to copy the information into</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetExtraChannelBlendInfo(JxlDecoderPtr dec, nuint index, ref JxlBlendInfo blend_info)
	{
		JxlDecoderStatus result;
		fixed (JxlBlendInfo* _blend_info_native = &blend_info)
		{
			result = __PInvoke(dec, index, _blend_info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetExtraChannelBlendInfo", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, nuint __index_native, JxlBlendInfo* __blend_info_native);
	}

	/// <summary>
	/// Returns the minimum size in bytes of the image output pixel buffer for the
	/// given format. This is the buffer for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />.
	/// Requires that the basic image information is available in the decoder in the
	/// case of coalescing enabled (default). In case coalescing is disabled, this
	/// can only be called after the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> event occurs. In that case,
	/// it will return the size required to store the possibly cropped frame (which
	/// can be larger or smaller than the image dimensions).
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels.</param>
	/// <param name="size">output value, buffer size in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// information not available yet.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderImageOutBufferSize(JxlDecoderPtr dec, in JxlPixelFormat format, ref nuint size)
	{
		JxlDecoderStatus result;
		fixed (nuint* _size_native = &size)
		{
			fixed (JxlPixelFormat* _format_native = &format)
			{
				result = __PInvoke(dec, _format_native, _size_native);
			}
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderImageOutBufferSize", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nuint* __size_native);
	}

	/// <summary>
	/// Sets the buffer to write the full resolution image to. This can be set when
	/// the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> event occurs, must be set when the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedImageOutBuffer" /> event occurs, and applies only for the
	/// current frame. The size of the buffer must be at least as large as given
	/// by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderImageOutBufferSize(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.UIntPtr@)" />. The buffer follows the format described
	/// by <see cref="T:Starward.Codec.JpegXL.JxlPixelFormat" />. The buffer is owned by the caller.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels. Object owned by user and its contents
	/// are copied internally.</param>
	/// <param name="buffer">buffer type to output the pixel data to</param>
	/// <param name="size">size of buffer in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// size too small.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetImageOutBuffer(JxlDecoderPtr dec, in JxlPixelFormat format, nint buffer, nuint size)
	{
		JxlDecoderStatus result;
		fixed (JxlPixelFormat* _format_native = &format)
		{
			result = __PInvoke(dec, _format_native, buffer, size);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetImageOutBuffer", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nint __buffer_native, nuint __size_native);
	}

	/// <summary>
	/// Sets pixel output callback. This is an alternative to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />. This can be set when the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" />
	/// event occurs, must be set when the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedImageOutBuffer" /> event
	/// occurs, and applies only for the current frame. Only one of <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutCallback,System.IntPtr)" /> may be used
	/// for the same frame, not both at the same time.
	/// <para>
	/// The callback will be called multiple times, to receive the image
	/// data in small chunks. The callback receives a horizontal stripe of pixel
	/// data, `1` pixel high, xsize pixels wide, called a scanline. The xsize here is
	/// not the same as the full image width, the scanline may be a partial section,
	/// and xsize may differ between calls. The user can then process and/or copy the
	/// partial scanline to an image buffer. The callback may be called
	/// simultaneously by different threads when using a threaded parallel runner, on
	/// different pixels.
	/// </para>
	/// <para>
	/// If <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is not used, then each pixel will be visited
	/// exactly once by the different callback calls, during processing with one or
	/// more <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> calls. These pixels are decoded to full
	/// detail, they are not part of a lower resolution or lower quality progressive
	/// pass, but the final pass.
	/// </para>
	/// <para>
	/// If <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is used, then in addition each pixel will be
	/// visited zero or one times during the blocking <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> call.
	/// Pixels visited as a result of <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> may represent a lower
	/// resolution or lower quality intermediate progressive pass of the image. Any
	/// visited pixel will be of a quality at least as good or better than previous
	/// visits of this pixel. A pixel may be visited zero times if it cannot be
	/// decoded yet or if it was already decoded to full precision (this behavior is
	/// not guaranteed).
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels. Object owned by user; its contents are
	/// copied internally.</param>
	/// <param name="callback">the callback function receiving partial scanlines of pixel
	/// data.</param>
	/// <param name="opaque">optional user data, which will be passed on to the callback,
	/// may be NULL.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such
	/// as <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> already set.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetImageOutCallback(JxlDecoderPtr dec, in JxlPixelFormat format, JxlImageOutCallback callback, nint opaque)
	{
		nint _callback_native = ((callback != null) ? Marshal.GetFunctionPointerForDelegate(callback) : 0);
		JxlDecoderStatus result;
		fixed (JxlPixelFormat* _format_native = &format)
		{
			result = __PInvoke(dec, _format_native, _callback_native, opaque);
		}
		GC.KeepAlive(callback);
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetImageOutCallback", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nint __callback_native, nint __opaque_native);
	}

	/// <summary>
	/// Similar to <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutCallback(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,Starward.Codec.JpegXL.Decode.JxlImageOutCallback,System.IntPtr)" /> except that the callback is
	/// allowed an initialization phase during which it is informed of how many
	/// threads will call it concurrently, and those calls are further informed of
	/// which thread they are occurring in.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels. Object owned by user; its contents are
	/// copied internally.</param>
	/// <param name="init_callback">initialization callback.</param>
	/// <param name="run_callback">the callback function receiving partial scanlines of
	/// pixel data.</param>
	/// <param name="destroy_callback">clean-up callback invoked after all calls to @c
	/// run_callback. May be NULL if no clean-up is necessary.</param>
	/// <param name="init_opaque">optional user data passed to @c init_callback, may be NULL
	/// (unlike the return value from @c init_callback which may only be NULL if
	/// initialization failed).</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such
	/// as <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> having already been called.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetMultithreadedImageOutCallback(JxlDecoderPtr dec, in JxlPixelFormat format, JxlImageOutInitCallback init_callback, JxlImageOutRunCallback run_callback, JxlImageOutDestroyCallback destroy_callback, nint init_opaque)
	{
		nint _destroy_callback_native = ((destroy_callback != null) ? Marshal.GetFunctionPointerForDelegate(destroy_callback) : 0);
		nint _run_callback_native = ((run_callback != null) ? Marshal.GetFunctionPointerForDelegate(run_callback) : 0);
		nint _init_callback_native = ((init_callback != null) ? Marshal.GetFunctionPointerForDelegate(init_callback) : 0);
		JxlDecoderStatus result;
		fixed (JxlPixelFormat* _format_native = &format)
		{
			result = __PInvoke(dec, _format_native, _init_callback_native, _run_callback_native, _destroy_callback_native, init_opaque);
		}
		GC.KeepAlive(destroy_callback);
		GC.KeepAlive(run_callback);
		GC.KeepAlive(init_callback);
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetMultithreadedImageOutCallback", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nint __init_callback_native, nint __run_callback_native, nint __destroy_callback_native, nint __init_opaque_native);
	}

	/// <summary>
	/// Returns the minimum size in bytes of an extra channel pixel buffer for the
	/// given format. This is the buffer for <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetExtraChannelBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr,System.UInt32)" />.
	/// Requires the basic image information is available in the decoder.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels. The num_channels value is ignored and is
	/// always treated to be `1`.</param>
	/// <param name="size">output value, buffer size in bytes</param>
	/// <param name="index">which extra channel to get, matching the index used in <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetExtraChannelInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.UIntPtr,Starward.Codec.JpegXL.CodeStream.JxlExtraChannelInfo@)" />. Must be smaller than num_extra_channels in
	/// the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// information not available yet or invalid index.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderExtraChannelBufferSize(JxlDecoderPtr dec, in JxlPixelFormat format, ref nuint size, uint index)
	{
		JxlDecoderStatus result;
		fixed (nuint* _size_native = &size)
		{
			fixed (JxlPixelFormat* _format_native = &format)
			{
				result = __PInvoke(dec, _format_native, _size_native, index);
			}
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderExtraChannelBufferSize", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nuint* __size_native, uint __index_native);
	}

	/// <summary>
	/// Sets the buffer to write an extra channel to. This can be set when
	/// the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> or <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedImageOutBuffer" /> event occurs,
	/// and applies only for the current frame. The size of the buffer must be at
	/// least as large as given by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderExtraChannelBufferSize(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.UIntPtr@,System.UInt32)" />. The buffer
	/// follows the format described by <see cref="T:Starward.Codec.JpegXL.JxlPixelFormat" />, but where num_channels
	/// is `1`. The buffer is owned by the caller. The amount of extra channels is
	/// given by the num_extra_channels field in the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />,
	/// and the information of individual extra channels can be queried with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetExtraChannelInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.UIntPtr,Starward.Codec.JpegXL.CodeStream.JxlExtraChannelInfo@)" />. To get multiple extra channels, this function
	/// must be called multiple times, once for each wanted index. Not all images
	/// have extra channels. The alpha channel is an extra channel and can be gotten
	/// as part of the color channels when using an RGBA pixel buffer with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />, but additionally also can be gotten
	/// separately as extra channel. The color channels themselves cannot be gotten
	/// this way.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="format">format of the pixels. Object owned by user and its contents
	/// are copied internally. The num_channels value is ignored and is always
	/// treated to be `1`.</param>
	/// <param name="buffer">buffer type to output the pixel data to</param>
	/// <param name="size">size of buffer in bytes</param>
	/// <param name="index">which extra channel to get, matching the index used in <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderGetExtraChannelInfo(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.UIntPtr,Starward.Codec.JpegXL.CodeStream.JxlExtraChannelInfo@)" />. Must be smaller than num_extra_channels in
	/// the associated <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// size too small or invalid index.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetExtraChannelBuffer(JxlDecoderPtr dec, in JxlPixelFormat format, nint buffer, nuint size, uint index)
	{
		JxlDecoderStatus result;
		fixed (JxlPixelFormat* _format_native = &format)
		{
			result = __PInvoke(dec, _format_native, buffer, size, index);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetExtraChannelBuffer", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlPixelFormat* __format_native, nint __buffer_native, nuint __size_native, uint __index_native);
	}

	/// <summary>
	/// Sets output buffer for reconstructed JPEG codestream.
	/// <para>
	/// The data is owned by the caller and may be used by the decoder until <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is called or the decoder is destroyed or
	/// reset so must be kept alive until then.
	/// </para>
	/// <para>
	/// If a JPEG buffer was set before and released with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, bytes that the decoder has already output
	/// should not be included, only the remaining bytes output must be set.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="data">pointer to next bytes to write to</param>
	/// <param name="size">amount of bytes available starting from data</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if output buffer was already set and <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was not called on it, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" />
	/// otherwise</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetJPEGBuffer(JxlDecoderPtr dec, nint data, nuint size);

	/// <summary>
	/// Releases buffer which was provided with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />.
	/// <para>
	/// Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is required whenever
	/// a buffer is already set and a new buffer needs to be added with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, but is not required before <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderDestroy(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReset(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />.
	/// </para>
	/// <para>
	/// Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> when no buffer is set is
	/// not an error and returns `0`.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>the amount of bytes the decoder has not yet written to of the data
	/// set by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, or `0` if no buffer is set or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseJPEGBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was already called.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern nuint JxlDecoderReleaseJPEGBuffer(JxlDecoderPtr dec);

	/// <summary>
	/// Sets output buffer for box output codestream.
	/// <para>
	/// The data is owned by the caller and may be used by the decoder until <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is called or the decoder is destroyed or
	/// reset so must be kept alive until then.
	/// </para>
	/// <para>
	/// If for the current box a box buffer was set before and released with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />, bytes that the decoder has already output
	/// should not be included, only the remaining bytes output must be set.
	/// </para>
	/// <para>
	/// The <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> must be used at the next <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" />
	/// event or final <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> event to compute the size of the output
	/// box bytes.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="data">pointer to next bytes to write to</param>
	/// <param name="size">amount of bytes available starting from data</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if output buffer was already set and <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was not called on it, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" />
	/// otherwise</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetBoxBuffer(JxlDecoderPtr dec, nint data, nuint size);

	/// <summary>
	/// Releases buffer which was provided with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />.
	/// <para>
	/// Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> is required whenever
	/// a buffer is already set and a new buffer needs to be added with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, but is not required before <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderDestroy(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReset(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" />.
	/// </para>
	/// <para>
	/// Calling <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> when no buffer is set is
	/// not an error and returns `0`.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>the amount of bytes the decoder has not yet written to of the data
	/// set by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.IntPtr,System.UIntPtr)" />, or `0` if no buffer is set or <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> was already called.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern nuint JxlDecoderReleaseBoxBuffer(JxlDecoderPtr dec);

	/// <summary>
	/// Configures whether to get boxes in raw mode or in decompressed mode. In raw
	/// mode, boxes are output as their bytes appear in the container file, which may
	/// be decompressed, or compressed if their type is "brob". In decompressed mode,
	/// "brob" boxes are decompressed with Brotli before outputting them. The size of
	/// the decompressed stream is not known before the decompression has already
	/// finished.
	/// <para>
	/// The default mode is raw. This setting can only be changed before decoding, or
	/// directly after a <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> event, and is remembered until the decoder
	/// is reset or destroyed.
	/// </para>
	/// <para>
	/// Enabling decompressed mode requires Brotli support from the library.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="decompress">JXL_TRUE to transparently decompress, JXL_FALSE
	/// to get boxes in raw mode.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if decompressed mode is set and Brotli is not
	/// available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlDecoderStatus JxlDecoderSetDecompressBoxes(JxlDecoderPtr dec, [MarshalAs(UnmanagedType.Bool)] bool decompress)
	{
		int _decompress_native = (decompress ? 1 : 0);
		return __PInvoke(dec, _decompress_native);
		[DllImport("jxl", EntryPoint = "JxlDecoderSetDecompressBoxes", ExactSpelling = true)]
		static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, int __decompress_native);
	}

	/// <summary>
	/// Outputs the type of the current box, after a <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> event occurred,
	/// as `4` characters without null termination character. In case of a compressed
	/// "brob" box, this will return "brob" if the decompressed argument is
	/// <see langword="false" />, or the underlying box type if the decompressed argument is
	/// <see langword="true" />.
	/// <para>
	/// The following box types are currently described in ISO/IEC 18181-2:
	/// <list type="bullet">
	/// <item><description>"Exif": a box with EXIF metadata.  Starts with a 4-byte tiff header offset
	/// (big-endian uint32) that indicates the start of the actual EXIF data
	/// (which starts with a tiff header). Usually the offset will be zero and the
	/// EXIF data starts immediately after the offset field. The Exif orientation
	/// should be ignored by applications; the JPEG XL codestream orientation
	/// takes precedence and libjxl will by default apply the correct orientation
	/// automatically (see <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetKeepOrientation(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" />).</description></item>
	/// <item><description>"xml ": a box with XML data, in particular XMP metadata.</description></item>
	/// <item><description>"jumb": a JUMBF superbox (JPEG Universal Metadata Box Format, ISO/IEC 19566-5).</description></item>
	/// <item><description>"JXL ": mandatory signature box, must come first, `12` bytes long
	/// including the box header</description></item>
	/// <item><description>"ftyp": a second mandatory signature box, must come second, `20` bytes
	/// long including the box header</description></item>
	/// <item><description>"jxll": a JXL level box. This indicates if the codestream is level `5` or
	/// level `10` compatible. If not present, it is level `5`. Level `10` allows
	/// more features such as very high image resolution and bit-depths above `16`
	/// bits per channel. Added automatically by the encoder when
	/// JxlEncoderSetCodestreamLevel is used</description></item>
	/// <item><description>"jxlc": a box with the image codestream, in case the codestream is not
	/// split across multiple boxes. The codestream contains the JPEG XL image
	/// itself, including the basic info such as image dimensions, ICC color
	/// profile, and all the pixel data of all the image frames.</description></item>
	/// <item><description>"jxlp": a codestream box in case it is split across multiple boxes.
	/// The contents are the same as in case of a jxlc box, when concatenated.</description></item>
	/// <item><description>"brob": a Brotli-compressed box, which otherwise represents an existing
	/// type of box such as Exif or "xml ". When <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetDecompressBoxes(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" />
	/// is set to <see langword="true" />, these boxes will be transparently decompressed by the
	/// decoder.</description></item>
	/// <item><description>"jxli": frame index box, can list the keyframes in case of a JPEG XL
	/// animation allowing the decoder to jump to individual frames more
	/// efficiently.</description></item>
	/// <item><description>"jbrd": JPEG reconstruction box, contains the information required to
	/// byte-for-byte losslessly reconstruct a JPEG-1 image. The JPEG DCT
	/// coefficients (pixel content) themselves as well as the ICC profile are
	/// encoded in the JXL codestream (jxlc or jxlp) itself. EXIF, XMP and JUMBF
	/// metadata is encoded in the corresponding boxes. The jbrd box itself
	/// contains information such as the remaining app markers of the JPEG-1 file
	/// and everything else required to fit the information together into the
	/// exact original JPEG file.</description></item>
	/// </list>
	/// Other application-specific boxes can exist. Their typename should not begin
	/// with "jxl" or "JXL" or conflict with other existing typenames.
	/// </para>
	/// <para>
	/// The signature, jxl* and jbrd boxes are processed by the decoder and would
	/// typically be ignored by applications. The typical way to use this function is
	/// to check if an encountered box contains metadata that the application is
	/// interested in (e.g. EXIF or XMP metadata), in order to conditionally set a
	/// box buffer.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="type">buffer to copy the type into</param>
	/// <param name="decompressed">which box type to get: <see langword="false" /> to get the raw box type,
	/// which can be "brob", <see langword="true" />, get the underlying box type.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if the value is available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if
	/// not, for example the JPEG XL file does not use the container format.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetBoxType(JxlDecoderPtr dec, ref JxlBoxType type, [MarshalAs(UnmanagedType.Bool)] bool decompressed)
	{
		int _decompressed_native = (decompressed ? 1 : 0);
		JxlDecoderStatus result;
		fixed (JxlBoxType* _type_native = &type)
		{
			result = __PInvoke(dec, _type_native, _decompressed_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetBoxType", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlBoxType* __type_native, int __decompressed_native);
	}

	/// <summary>
	/// Returns the size of a box as it appears in the container file, after the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> event. This includes all the box headers.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="size">raw size of the box in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if no box size is available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" />
	/// otherwise.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetBoxSizeRaw(JxlDecoderPtr dec, ref ulong size)
	{
		JxlDecoderStatus result;
		fixed (ulong* _size_native = &size)
		{
			result = __PInvoke(dec, _size_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetBoxSizeRaw", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, ulong* __size_native);
	}

	/// <summary>
	/// Returns the size of the contents of a box, after the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Box" /> event. This does not include any of the headers of the box. For
	/// compressed "brob" boxes, this is the size of the compressed content. Even
	/// when <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetDecompressBoxes(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,System.Boolean)" /> is enabled, the return value of
	/// function does not change, and the decompressed size is not known before it
	/// has already been decompressed and output.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="size">size of the payload of the box in bytes</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> if no box size is available, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" />
	/// otherwise.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderGetBoxSizeContents(JxlDecoderPtr dec, ref ulong size)
	{
		JxlDecoderStatus result;
		fixed (ulong* _size_native = &size)
		{
			result = __PInvoke(dec, _size_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderGetBoxSizeContents", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, ulong* __size_native);
	}

	/// <summary>
	/// Configures at which progressive steps in frame decoding these <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FrameProgression" /> event occurs. The default value for the level
	/// of detail if this function is never called is `kDC`.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="detail">at which level of detail to trigger <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FrameProgression" /></param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// an invalid value for the progressive detail.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderSetProgressiveDetail(JxlDecoderPtr dec, JxlProgressiveDetail detail);

	/// <summary>
	/// Returns the intended downsampling ratio for the progressive frame produced
	/// by <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderFlushImage(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> after the latest <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FrameProgression" />
	/// event.
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns>The intended downsampling ratio, can be `1`, `2`, `4` or `8`.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern nuint JxlDecoderGetIntendedDownsamplingRatio(JxlDecoderPtr dec);

	/// <summary>
	/// Outputs progressive step towards the decoded image so far when only partial
	/// input was received. If the flush was successful, the buffer set with <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> will contain partial image data.
	/// <para>
	/// Can be called when <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderProcessInput(Starward.Codec.JpegXL.Decode.JxlDecoderPtr)" /> returns <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.NeedMoreInput" />, after the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Frame" /> event already occurred
	/// and before the <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.FullImage" /> event occurred for a frame.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> if image data was flushed to the output buffer,
	/// or <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> when no flush was done, e.g. if not enough image
	/// data was available yet even for flush, or no output buffer was set yet.
	/// This error is not fatal, it only indicates no flushed image is available
	/// right now. Regular decoding can still be performed.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlDecoderStatus JxlDecoderFlushImage(JxlDecoderPtr dec);

	/// <summary>
	/// Sets the bit depth of the output buffer or callback.
	/// <para>
	/// Can be called after <see cref="M:Starward.Codec.JpegXL.Decode.JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(Starward.Codec.JpegXL.Decode.JxlDecoderPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> or
	/// JxlDecoderSetImageOutCallback. For float pixel data types, only the default
	/// ::JXL_BIT_DEPTH_FROM_PIXEL_FORMAT setting is supported.
	/// </para>
	/// </summary>
	/// <param name="dec">decoder object</param>
	/// <param name="bit_depth">the bit depth setting of the pixel output</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Decode.JxlDecoderStatus.Error" /> on error, such as
	/// incompatible custom bit depth and pixel data type.</returns>
	[SkipLocalsInit]
	public unsafe static JxlDecoderStatus JxlDecoderSetImageOutBitDepth(JxlDecoderPtr dec, in JxlBitDepth bit_depth)
	{
		JxlDecoderStatus result;
		fixed (JxlBitDepth* _bit_depth_native = &bit_depth)
		{
			result = __PInvoke(dec, _bit_depth_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlDecoderSetImageOutBitDepth", ExactSpelling = true)]
		unsafe static extern JxlDecoderStatus __PInvoke(JxlDecoderPtr __dec_native, JxlBitDepth* __bit_depth_native);
	}
}
