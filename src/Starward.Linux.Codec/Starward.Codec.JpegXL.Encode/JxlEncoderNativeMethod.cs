using System;
using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Starward.Codec.JpegXL.CMS;
using Starward.Codec.JpegXL.CodeStream;

namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// Encoding API for JPEG XL.
/// </summary>
public static class JxlEncoderNativeMethod
{
	private const string LibraryName = "jxl";

	/// <summary>
	/// Encoder library version.
	/// </summary>
	/// <returns>the encoder library version as an integer:
	/// MAJOR_VERSION * 1000000 + MINOR_VERSION * 1000 + PATCH_VERSION. For example,
	/// version 1.2.3 would return 1002003.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern uint JxlEncoderVersion();

	/// <summary>
	/// Creates an instance of <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> and initializes it.
	/// <para><paramref name="memoryManager" /> will be used for all the library dynamic allocations made
	/// from this instance. The parameter may be <see langword="default" />, in which case the default
	/// allocator will be used. See jpegxl/memory_manager.h for details.</para>
	/// </summary>
	/// <param name="memoryManager">custom allocator function. It may be <see langword="default" />. The memory manager will be copied internally.</param>
	/// <returns>
	/// <para><see langword="null" /> if the instance can not be allocated or initialized</para>
	/// <para>pointer to initialized <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> otherwise</para>
	/// </returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderPtr JxlEncoderCreate(in JxlMemoryManager memoryManager)
	{
		JxlEncoderPtr result;
		fixed (JxlMemoryManager* _memoryManager_native = &memoryManager)
		{
			result = __PInvoke(_memoryManager_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderCreate", ExactSpelling = true)]
		unsafe static extern JxlEncoderPtr __PInvoke(JxlMemoryManager* __memoryManager_native);
	}

	/// <summary>
	/// Creates an instance of <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> and initializes it.
	/// <para><paramref name="memoryManager" /> will be used for all the library dynamic allocations made
	/// from this instance. The parameter may be <see langword="default" />, in which case the default
	/// allocator will be used. See jpegxl/memory_manager.h for details.</para>
	/// </summary>
	/// <param name="memoryManager">custom allocator function. It may be <see langword="default" />. The memory manager will be copied internally.</param>
	/// <returns>
	/// <para><see langword="null" /> if the instance can not be allocated or initialized</para>
	/// <para>pointer to initialized <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> otherwise</para>
	/// </returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderPtr JxlEncoderCreate(JxlMemoryManagerPtr memoryManager = default(JxlMemoryManagerPtr));

	/// <summary>
	/// Re-initializes a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> instance, so it can be re-used for encoding
	/// another image. All state and settings are reset as if the object was
	/// newly created with <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCreate(Starward.Codec.JpegXL.Encode.JxlMemoryManagerPtr)" />, but the memory manager is kept.
	/// </summary>
	/// <param name="enc">instance to be re-initialized.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderReset(JxlEncoderPtr enc);

	/// <summary>
	/// Deinitializes and frees a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> instance.
	/// </summary>
	/// <param name="enc">instance to be cleaned up and deallocated.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderDestroy(JxlEncoderPtr enc);

	/// <summary>
	/// Sets the color management system (CMS) that will be used for color conversion
	/// (if applicable) during encoding. May only be set before starting encoding. If
	/// left unset, the default CMS implementation will be used.
	/// </summary>
	/// <param name="enc">encoder object</param>
	/// <param name="cms">structure representing a CMS implementation. See <see cref="T:Starward.Codec.JpegXL.CMS.JxlCmsInterface" /> for more details.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderSetCms(JxlEncoderPtr enc, JxlCmsInterface cms);

	/// <summary>
	/// Set the parallel runner for multithreading. May only be set before starting encoding.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="parallel_runner">function pointer to runner for multithreading. It may
	/// be <see langword="null" /> to use the default, single-threaded, runner. A multithreaded
	/// runner should be set to reach fast performance.</param>
	/// <param name="parallel_runner_opaque">opaque pointer for parallel_runner, <see cref="T:Starward.Codec.JpegXL.ParallelRunner.JxlThreadParallelRunnerPtr" /> or <see cref="T:Starward.Codec.JpegXL.ParallelRunner.JxlResizableParallelRunnerPtr" />.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the runner was set, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise (the previous runner remains set).</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetParallelRunner(JxlEncoderPtr enc, nint parallel_runner, nint parallel_runner_opaque);

	/// <summary>
	/// Get the (last) error code in case <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> was returned.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <returns>the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderError" /> that caused the (last) <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> to be returned.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderError JxlEncoderGetError(JxlEncoderPtr enc);

	/// <summary>
	/// Encodes a JPEG XL file using the available bytes. <c>avail_out</c> indicates how
	/// many output bytes are available, and <c>next_out</c> points to the input bytes.
	/// <c>avail_out</c> will be decremented by the amount of bytes that have been
	/// processed by the encoder and <c>next_out</c> will be incremented by the same
	/// amount, so <c>next_out</c> will now point at the amount of <c>avail_out</c> unprocessed
	/// bytes.
	/// <para>
	/// The returned status indicates whether the encoder needs more output bytes.
	/// When the return value is not <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> or <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" />, the
	/// encoding requires more <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderProcessOutput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr@,System.UIntPtr@)" /> calls to continue.
	/// </para>
	/// <para>
	/// The caller must guarantee that <c>avail_out</c> &gt;= 32 when calling
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderProcessOutput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr@,System.UIntPtr@)" />; otherwise, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.NeedMoreOutput" /> will
	/// be returned. It is guaranteed that, if <c>avail_out</c> &gt;= 32, at least one byte of
	/// output will be written.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="next_out">pointer to next bytes to write to.</param>
	/// <param name="avail_out">amount of bytes available starting from <c>next_out</c>.</param>
	/// <returns>
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> when encoding finished and all events handled.
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> when encoding failed, e.g. invalid input.
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.NeedMoreOutput" /> more output buffer is necessary.
	/// </returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderProcessOutput(JxlEncoderPtr enc, ref nint next_out, ref nuint avail_out)
	{
		JxlEncoderStatus result;
		fixed (nuint* _avail_out_native = &avail_out)
		{
			fixed (nint* _next_out_native = &next_out)
			{
				result = __PInvoke(enc, _next_out_native, _avail_out_native);
			}
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderProcessOutput", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, nint* __next_out_native, nuint* __avail_out_native);
	}

	/// <summary>
	/// Sets the frame information for this frame to the encoder. This includes
	/// animation information such as frame duration to store in the frame header.
	/// The frame header fields represent the frame as passed to the encoder, but not
	/// necessarily the exact values as they will be encoded file format: the encoder
	/// could change crop and blending options of a frame for more efficient encoding
	/// or introduce additional internal frames. Animation duration and time code
	/// information is not altered since those are immutable metadata of the frame.
	/// <para>
	/// It is not required to use this function, however if have_animation is set
	/// to true in the basic info, then this function should be used to set the
	/// time duration of this individual frame. By default individual frames have a
	/// time duration of 0, making them form a composite still. See <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlFrameHeader" /> 
	/// for more information.
	/// </para>
	/// <para>
	/// This information is stored in the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" /> and so is used
	/// for any frame encoded with these <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" />. It is ok to
	/// change between <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> calls, each added image frame
	/// will have the frame header that was set in the options at the time of calling
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />.
	/// </para>
	/// <para>
	/// The is_last and name_length fields of the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlFrameHeader" /> are ignored,
	/// use <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCloseFrames(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> to indicate last frame, and <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameName(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.String)" /> 
	/// to indicate the name and its length instead.
	/// Calling this function will clear any name that was previously set with 
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameName(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.String)" />.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="frame_header">frame header data to set. Object owned by the caller and
	/// does not need to be kept in memory, its information is copied internally.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetFrameHeader(JxlEncoderFrameSettingsPtr frame_settings, in JxlFrameHeader frame_header)
	{
		JxlEncoderStatus result;
		fixed (JxlFrameHeader* _frame_header_native = &frame_header)
		{
			result = __PInvoke(frame_settings, _frame_header_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetFrameHeader", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, JxlFrameHeader* __frame_header_native);
	}

	/// <summary>
	/// Sets blend info of an extra channel. The blend info of extra channels is set
	/// separately from that of the color channels, the color channels are set with
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameHeader(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.CodeStream.JxlFrameHeader@)" />.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="index">index of the extra channel to use.</param>
	/// <param name="blend_info">blend info to set for the extra channel</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetExtraChannelBlendInfo(JxlEncoderFrameSettingsPtr frame_settings, nuint index, in JxlBlendInfo blend_info)
	{
		JxlEncoderStatus result;
		fixed (JxlBlendInfo* _blend_info_native = &blend_info)
		{
			result = __PInvoke(frame_settings, index, _blend_info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetExtraChannelBlendInfo", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, nuint __index_native, JxlBlendInfo* __blend_info_native);
	}

	/// <summary>
	/// Sets the name of the animation frame. This function is optional, frames are
	/// not required to have a name. This setting is a part of the frame header, and
	/// the same principles as for <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameHeader(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.CodeStream.JxlFrameHeader@)" /> apply. The
	/// name_length field of <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlFrameHeader" /> is ignored by the encoder, this
	/// function determines the name length instead as the length in bytes of the C
	/// string.
	/// <para>
	/// The maximum possible name length is 1071 bytes (excluding terminating null
	/// character).
	/// </para>
	/// <para>
	/// Calling <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameHeader(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.CodeStream.JxlFrameHeader@)" /> clears any name that was
	/// previously set.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="frame_name">name of the next frame to be encoded, as a UTF-8 encoded C
	/// string (zero terminated). Owned by the caller, and copied internally.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetFrameName(JxlEncoderFrameSettingsPtr frame_settings, [MarshalAs(UnmanagedType.LPUTF8Str)] string frame_name)
	{
		byte* ptr = default;
		JxlEncoderStatus jxlEncoderStatus = JxlEncoderStatus.Success;
		scoped Utf8StringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		try
		{
			Span<byte> buffer = stackalloc byte[Utf8StringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(frame_name, buffer);
			ptr = managedToUnmanagedIn.ToUnmanaged();
			return __PInvoke(frame_settings, ptr);
		}
		finally
		{
			managedToUnmanagedIn.Free();
		}
		[DllImport("jxl", EntryPoint = "JxlEncoderSetFrameName", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, byte* __frame_name_native);
	}

	/// <summary>
	/// Sets the bit depth of the input buffer.
	/// <para>
	/// For float pixel formats, only the default <see cref="F:Starward.Codec.JpegXL.JxlBitDepthType.FromPixelFormat" />
	/// setting is allowed, while for unsigned pixel formats,
	/// <see cref="F:Starward.Codec.JpegXL.JxlBitDepthType.FromCodestream" /> setting is also allowed. See the comment on
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> for the effects of the bit depth setting.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="bit_depth">the bit depth setting of the pixel input</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetFrameBitDepth(JxlEncoderFrameSettingsPtr frame_settings, in JxlBitDepth bit_depth)
	{
		JxlEncoderStatus result;
		fixed (JxlBitDepth* _bit_depth_native = &bit_depth)
		{
			result = __PInvoke(frame_settings, _bit_depth_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetFrameBitDepth", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, JxlBitDepth* __bit_depth_native);
	}

	/// <summary>
	/// Sets the buffer to read JPEG encoded bytes from for the next frame to encode.
	/// <para>
	/// If <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetBasicInfo(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,Starward.Codec.JpegXL.CodeStream.JxlBasicInfo@)" /> has not yet been called, calling
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddJPEGFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.IntPtr,System.UIntPtr)" /> will implicitly call it with the parameters of
	/// the added JPEG frame.
	/// </para>
	/// <para>
	/// If <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetColorEncoding(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@)" /> or <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetICCProfile(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr,System.UIntPtr)" /> has not
	/// yet been called, calling <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddJPEGFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.IntPtr,System.UIntPtr)" /> will implicitly call it
	/// with the parameters of the added JPEG frame.
	/// </para>
	/// <para>
	/// If the encoder is set to store JPEG reconstruction metadata using
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderStoreJPEGMetadata(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Boolean)" /> and a single JPEG frame is added, it will be
	/// possible to losslessly reconstruct the JPEG codestream.
	/// </para>
	/// <para>
	/// If this is the last frame, <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCloseInput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> or
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCloseFrames(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> must be called before the next
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderProcessOutput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr@,System.UIntPtr@)" /> call.
	/// </para>
	/// <para>
	/// Note, this can only be used to add JPEG frames for lossless compression. To
	/// encode with lossy compression, the JPEG must be decoded manually and a pixel
	/// buffer added using <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="buffer">bytes to read JPEG from. Owned by the caller and its contents
	/// are copied internally.</param>
	/// <param name="size">size of buffer in bytes.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderAddJPEGFrame(JxlEncoderFrameSettingsPtr frame_settings, nint buffer, nuint size);

	/// <summary>
	/// Sets the buffer to read pixels from for the next image to encode. Must call
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetBasicInfo(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,Starward.Codec.JpegXL.CodeStream.JxlBasicInfo@)" /> before <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />.
	/// <para>
	/// Currently only some data types for pixel formats are supported:
	/// <list type="bullet">
	/// <item><description><see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt8" />, with range 0..255</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt16" />, with range 0..65535</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.JxlDataType.Float16" />, with nominal range 0..1</description></item>
	/// <item><description><see cref="F:Starward.Codec.JpegXL.JxlDataType.Float" />, with nominal range 0..1</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Note: the sample data type in pixel_format is allowed to be different from
	/// what is described in the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />. The type in pixel_format,
	/// together with an optional <see cref="T:Starward.Codec.JpegXL.JxlBitDepth" /> parameter set by
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameBitDepth(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlBitDepth@)" /> describes the format of the uncompressed pixel
	/// buffer. The bits_per_sample and exponent_bits_per_sample in the
	/// <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" /> describes what will actually be encoded in the JPEG XL
	/// codestream. For example, to encode a 12-bit image, you would set
	/// bits_per_sample to 12, while the input frame buffer can be in the following
	/// formats:
	/// <list type="bullet">
	/// <item><description>if pixel format is in <see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt16" /> with default bit depth setting
	/// (i.e. <see cref="F:Starward.Codec.JpegXL.JxlBitDepthType.FromPixelFormat" />), input sample values are
	/// rescaled to 16-bit, i.e. multiplied by 65535/4095;</description></item>
	/// <item><description>if pixel format is in <see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt16" /> with
	/// <see cref="F:Starward.Codec.JpegXL.JxlBitDepthType.FromCodestream" /> bit depth setting, input sample values are
	/// provided unscaled;</description></item>
	/// <item><description>if pixel format is in <see cref="F:Starward.Codec.JpegXL.JxlDataType.Float" />, input sample values are
	/// rescaled to 0..1, i.e.  multiplied by 1.f/4095.f. While it is allowed, it is
	/// obviously not recommended to use a pixel_format with lower precision than
	/// what is specified in the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// We support interleaved channels as described by the <see cref="T:Starward.Codec.JpegXL.JxlPixelFormat" />:
	/// <list type="bullet">
	/// <item><description>single-channel data, e.g. grayscale</description></item>
	/// <item><description>single-channel + alpha</description></item>
	/// <item><description>trichromatic, e.g. RGB</description></item>
	/// <item><description>trichromatic + alpha</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Extra channels not handled here need to be set by
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetExtraChannelBuffer(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr,System.UInt32)" />.
	/// If the image has alpha, and alpha is not passed here, it will implicitly be
	/// set to all-opaque (an alpha value of 1.0 everywhere).
	/// </para>
	/// <para>
	/// The pixels are assumed to be encoded in the original profile that is set with
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetColorEncoding(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,Starward.Codec.JpegXL.CMS.JxlColorEncoding@)" /> or <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetICCProfile(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr,System.UIntPtr)" />. If none of
	/// these functions were used, the pixels are assumed to be nonlinear sRGB for
	/// integer data types (<see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt8" />, <see cref="F:Starward.Codec.JpegXL.JxlDataType.UInt16" />), and linear
	/// sRGB for floating point data types (<see cref="F:Starward.Codec.JpegXL.JxlDataType.Float16" />,
	/// <see cref="F:Starward.Codec.JpegXL.JxlDataType.Float" />).
	/// </para>
	/// <para>
	/// Sample values in floating-point pixel formats are allowed to be outside the
	/// nominal range, e.g. to represent out-of-sRGB-gamut colors in the
	/// uses_original_profile=false case. They are however not allowed to be NaN or
	/// +-infinity.
	/// </para>
	/// <para>
	/// If this is the last frame, <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCloseInput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> or
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderCloseFrames(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> must be called before the next
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderProcessOutput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr@,System.UIntPtr@)" /> call.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="pixel_format">format for pixels. Object owned by the caller and its
	/// contents are copied internally.</param>
	/// <param name="buffer">buffer type to input the pixel data from. Owned by the caller
	/// and its contents are copied internally.</param>
	/// <param name="size">size of buffer in bytes. This size should match what is implied
	/// by the frame dimensions and the pixel format.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderAddImageFrame(JxlEncoderFrameSettingsPtr frame_settings, in JxlPixelFormat pixel_format, nint buffer, nuint size)
	{
		JxlEncoderStatus result;
		fixed (JxlPixelFormat* _pixel_format_native = &pixel_format)
		{
			result = __PInvoke(frame_settings, _pixel_format_native, buffer, size);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderAddImageFrame", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, JxlPixelFormat* __pixel_format_native, nint __buffer_native, nuint __size_native);
	}

	/// <summary>
	/// Sets the output processor for the encoder. This processor determines how the
	/// encoder will handle buffering, writing, seeking (if supported), and
	/// setting a finalized position during the encoding process.
	///
	/// This should not be used when using JxlEncoderProcessOutput.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="output_processor">the struct containing the callbacks for managing
	/// output.</param>
	/// <returns>JXL_ENC_SUCCESS on success, JXL_ENC_ERROR on error.</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetOutputProcessor(JxlEncoderPtr enc, in JxlEncoderOutputProcessor output_processor)
	{
		JxlEncoderStatus result;
		fixed (JxlEncoderOutputProcessor* _output_processor_native = &output_processor)
		{
			result = __PInvoke(enc, _output_processor_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetOutputProcessor", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, JxlEncoderOutputProcessor* __output_processor_native);
	}

	/// <summary>
	/// Flushes any buffered input in the encoder, ensuring that all available input
	/// data has been processed and written to the output.
	///
	/// This function can only be used after JxlEncoderSetOutputProcessor.
	/// Before making the last call to JxlEncoderFlushInput, users should call
	/// JxlEncoderCloseInput to signal the end of input data.
	///
	/// This should not be used when using JxlEncoderProcessOutput.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <returns>JXL_ENC_SUCCESS on success, JXL_ENC_ERROR on error.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderFlushInput(JxlEncoderPtr enc);

	/// <summary>
	/// Adds a frame to the encoder using a chunked input source.
	///
	/// This function gives a way to encode a frame by providing pixel data in a
	/// chunked or streaming manner, which can be especially useful when dealing with
	/// large images that may not fit entirely in memory or when trying to optimize
	/// memory usage. The input data is provided through callbacks defined in the
	/// JxlChunkedFrameInputSource struct. Once the frame data has been
	/// completely retrieved, this function will flush the input and close it if it
	/// is the last frame.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="is_last_frame">indicates if this is the last frame.</param>
	/// <param name="chunked_frame_input">struct providing callback methods for retrieving
	/// pixel data in chunks.</param>
	/// <returns>Returns a status indicating the success or failure of adding the
	/// frame.</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderAddChunkedFrame(JxlEncoderFrameSettingsPtr frame_settings, [MarshalAs(UnmanagedType.Bool)] bool is_last_frame, in JxlChunkedFrameInputSource chunked_frame_input)
	{
		int _is_last_frame_native = (is_last_frame ? 1 : 0);
		JxlEncoderStatus result;
		fixed (JxlChunkedFrameInputSource* _chunked_frame_input_native = &chunked_frame_input)
		{
			result = __PInvoke(frame_settings, _is_last_frame_native, _chunked_frame_input_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderAddChunkedFrame", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, int __is_last_frame_native, JxlChunkedFrameInputSource* __chunked_frame_input_native);
	}

	/// <summary>
	/// Sets the buffer to read pixels from for an extra channel at a given index.
	/// <para>
	/// The index must be smaller than the num_extra_channels given in the
	/// <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />. The <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetExtraChannelInfo(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.UIntPtr,Starward.Codec.JpegXL.CodeStream.JxlExtraChannelInfo@)" /> must have been called for this
	/// index.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="pixel_format">format for pixels. Object owned by the caller and its
	/// contents are copied internally. The same restrictions as in
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" /> apply. The number of channels in the pixel format must
	/// be 1.</param>
	/// <param name="buffer">buffer type to input the pixel data from. Owned by the caller
	/// and its contents are copied internally.</param>
	/// <param name="size">size of buffer in bytes. This size should match what is implied
	/// by the frame dimensions and the pixel format.</param>
	/// <param name="index">index of the extra channel to set.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetExtraChannelBuffer(JxlEncoderFrameSettingsPtr frame_settings, in JxlPixelFormat pixel_format, nint buffer, nuint size, uint index)
	{
		JxlEncoderStatus result;
		fixed (JxlPixelFormat* _pixel_format_native = &pixel_format)
		{
			result = __PInvoke(frame_settings, _pixel_format_native, buffer, size, index);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetExtraChannelBuffer", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, JxlPixelFormat* __pixel_format_native, nint __buffer_native, nuint __size_native, uint __index_native);
	}

	/// <summary>
	/// Adds a metadata box to the file format. <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderProcessOutput(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.IntPtr@,System.UIntPtr@)" /> must be
	/// used to effectively write the box to the output. <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderUseBoxes(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> must
	/// be enabled before using this function.
	/// <para>
	/// Boxes allow inserting application-specific data and metadata (Exif, XML/XMP,
	/// JUMBF and user defined boxes).
	/// </para>
	/// <para>
	/// The box format follows ISO BMFF and shares features and box types with other
	/// image and video formats, including the Exif, XML and JUMBF boxes. The box
	/// format for JPEG XL is specified in ISO/IEC 18181-2.
	/// </para>
	/// <para>
	/// Boxes in general don't contain other boxes inside, except a JUMBF superbox.
	/// Boxes follow each other sequentially and are byte-aligned. If the container
	/// format is used, the JXL stream consists of concatenated boxes.
	/// It is also possible to use a direct codestream without boxes, but in that
	/// case metadata cannot be added.
	/// </para>
	/// <para>
	/// Each box generally has the following byte structure in the file:
	/// <list type="bullet">
	/// <item><description>4 bytes: box size including box header (Big endian. If set to 0, an
	/// 8-byte 64-bit size follows instead).</description></item>
	/// <item><description>4 bytes: type, e.g. "JXL " for the signature box, "jxlc" for a codestream
	/// box.</description></item>
	/// <item><description>N bytes: box contents.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Only the box contents are provided to the contents argument of this function,
	/// the encoder encodes the size header itself. Most boxes are written
	/// automatically by the encoder as needed ("JXL ", "ftyp", "jxll", "jxlc",
	/// "jxlp", "jxli", "jbrd"), and this function only needs to be called to add
	/// optional metadata when encoding from pixels (using
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddImageFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,Starward.Codec.JpegXL.JxlPixelFormat@,System.IntPtr,System.UIntPtr)" />). When recompressing JPEG files (using
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderAddJPEGFrame(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.IntPtr,System.UIntPtr)" />), if the input JPEG contains EXIF, XMP or JUMBF
	/// metadata, the corresponding boxes are already added automatically.
	/// </para>
	/// <para>
	/// Box types are given by 4 characters. The following boxes can be added with
	/// this function:
	/// <list type="bullet">
	/// <item><description>"Exif": a box with EXIF metadata, can be added by libjxl users, or is
	/// automatically added when needed for JPEG reconstruction. The contents of
	/// this box must be prepended by a 4-byte tiff header offset, which may
	/// be 4 zero bytes in case the tiff header follows immediately.
	/// The EXIF metadata must be in sync with what is encoded in the JPEG XL
	/// codestream, specifically the image orientation. While this is not
	/// recommended in practice, in case of conflicting metadata, the JPEG XL
	/// codestream takes precedence.</description></item>
	/// <item><description>"xml ": a box with XML data, in particular XMP metadata, can be added by
	/// libjxl users, or is automatically added when needed for JPEG reconstruction</description></item>
	/// <item><description>"jumb": a JUMBF superbox, which can contain boxes with different types of
	/// metadata inside. This box type can be added by the encoder transparently,
	/// and other libraries to create and handle JUMBF content exist.</description></item>
	/// <item><description>Application-specific boxes. Their typename should not begin with "jxl" or
	/// "JXL" or conflict with other existing typenames, and they should be
	/// registered with MP4RA (mp4ra.org).</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// These boxes can be stored uncompressed or Brotli-compressed (using a "brob"
	/// box), depending on the compress_box parameter.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="type">the box type, e.g. "Exif" for EXIF metadata, "xml " for XMP or
	/// IPTC metadata, "jumb" for JUMBF metadata.</param>
	/// <param name="contents">the full contents of the box, for example EXIF
	/// data. ISO BMFF box header must not be included, only the contents. Owned by
	/// the caller and its contents are copied internally.</param>
	/// <param name="size">size of the box contents.</param>
	/// <param name="compress_box">Whether to compress this box as a "brob" box. Requires
	/// Brotli support.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error, such as
	/// when using this function without <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderUseContainer(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Boolean)" />, or adding a box
	/// type that would result in an invalid file format.</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderAddBox(JxlEncoderPtr enc, in JxlBoxType type, nint contents, nuint size, [MarshalAs(UnmanagedType.Bool)] bool compress_box)
	{
		int _compress_box_native = (compress_box ? 1 : 0);
		JxlEncoderStatus result;
		fixed (JxlBoxType* _type_native = &type)
		{
			result = __PInvoke(enc, _type_native, contents, size, _compress_box_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderAddBox", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, JxlBoxType* __type_native, nint __contents_native, nuint __size_native, int __compress_box_native);
	}

	/// <summary>
	/// Indicates the intention to add metadata boxes. This allows
	/// JxlEncoderAddBox to be used. When using this function, then it is required
	/// to use JxlEncoderCloseBoxes at the end.
	///
	/// By default the encoder assumes no metadata boxes will be added.
	///
	/// This setting can only be set at the beginning, before encoding starts.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <returns>JXL_ENC_SUCCESS on success, JXL_ENC_ERROR on error</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderUseBoxes(JxlEncoderPtr enc);

	/// <summary>
	/// Declares that no further boxes will be added with JxlEncoderAddBox.
	/// This function must be called after the last box is added so the encoder knows
	/// the stream will be finished. It is not necessary to use this function if
	/// JxlEncoderUseBoxes is not used. Further frames may still be added.
	///
	/// Must be called between JxlEncoderAddBox of the last box
	/// and the next call to JxlEncoderProcessOutput, or
	/// JxlEncoderProcessOutput won't output the last box correctly.
	///
	/// NOTE: if you don't need to close frames and boxes at separate times, you can
	/// use JxlEncoderCloseInput instead to close both at once.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderCloseBoxes(JxlEncoderPtr enc);

	/// <summary>
	/// Declares that no frames will be added and JxlEncoderAddImageFrame and
	/// JxlEncoderAddJPEGFrame won't be called anymore. Further metadata boxes
	/// may still be added. This function or JxlEncoderCloseInput must be called
	/// after adding the last frame and the next call to
	/// JxlEncoderProcessOutput, or the frame won't be properly marked as last.
	///
	/// NOTE: if you don't need to close frames and boxes at separate times, you can
	/// use JxlEncoderCloseInput instead to close both at once.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderCloseFrames(JxlEncoderPtr enc);

	/// <summary>
	/// Closes any input to the encoder, equivalent to calling
	/// JxlEncoderCloseFrames as well as calling JxlEncoderCloseBoxes if needed.
	/// No further input of any kind may be given to the encoder, but further
	/// JxlEncoderProcessOutput calls should be done to create the final output.
	///
	/// The requirements of both JxlEncoderCloseFrames and
	/// JxlEncoderCloseBoxes apply to this function. Either this function or the
	/// other two must be called after the final frame and/or box, and the next
	/// JxlEncoderProcessOutput call, or the codestream won't be encoded
	/// correctly.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderCloseInput(JxlEncoderPtr enc);

	/// <summary>
	/// Sets the original color encoding of the image encoded by this encoder. This
	/// is an alternative to JxlEncoderSetICCProfile and only one of these two
	/// must be used. This one sets the color encoding as a JxlColorEncoding,
	/// while the other sets it as ICC binary data. Must be called after
	/// JxlEncoderSetBasicInfo.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="color">color encoding. Object owned by the caller and its contents are
	/// copied internally.</param>
	/// <returns>JXL_ENC_SUCCESS if the operation was successful,
	/// JXL_ENC_ERROR otherwise</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetColorEncoding(JxlEncoderPtr enc, in JxlColorEncoding color)
	{
		JxlEncoderStatus result;
		fixed (JxlColorEncoding* _color_native = &color)
		{
			result = __PInvoke(enc, _color_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetColorEncoding", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, JxlColorEncoding* __color_native);
	}

	/// <summary>
	/// Sets the original color encoding of the image encoded by this encoder as an
	/// ICC color profile. This is an alternative to JxlEncoderSetColorEncoding
	/// and only one of these two must be used. This one sets the color encoding as
	/// ICC binary data, while the other defines it as a JxlColorEncoding. Must
	/// be called after JxlEncoderSetBasicInfo.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="icc_profile">bytes of the original ICC profile</param>
	/// <param name="size">size of the icc_profile buffer in bytes</param>
	/// <returns>JXL_ENC_SUCCESS if the operation was successful,
	/// JXL_ENC_ERROR otherwise</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetICCProfile(JxlEncoderPtr enc, nint icc_profile, nuint size);

	/// <summary>
	/// Initializes a JxlBasicInfo struct to default values.
	/// For forwards-compatibility, this function has to be called before values
	/// are assigned to the struct fields.
	/// The default values correspond to an 8-bit RGB image, no alpha or any
	/// other extra channels.
	/// </summary>
	/// <param name="info">global image metadata. Object owned by the caller.</param>
	[SkipLocalsInit]
	public unsafe static void JxlEncoderInitBasicInfo(ref JxlBasicInfo info)
	{
		fixed (JxlBasicInfo* _info_native = &info)
		{
			__PInvoke(_info_native);
		}
		[DllImport("jxl", EntryPoint = "JxlEncoderInitBasicInfo", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlBasicInfo* __info_native);
	}

	/// <summary>
	/// Initializes a JxlFrameHeader struct to default values.
	/// For forwards-compatibility, this function has to be called before values
	/// are assigned to the struct fields.
	/// The default values correspond to a frame with no animation duration and the
	/// 'replace' blend mode. After using this function, For animation duration must
	/// be set, for composite still blend settings must be set.
	/// </summary>
	/// <param name="frame_header">frame metadata. Object owned by the caller.</param>
	[SkipLocalsInit]
	public unsafe static void JxlEncoderInitFrameHeader(ref JxlFrameHeader frame_header)
	{
		fixed (JxlFrameHeader* _frame_header_native = &frame_header)
		{
			__PInvoke(_frame_header_native);
		}
		[DllImport("jxl", EntryPoint = "JxlEncoderInitFrameHeader", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlFrameHeader* __frame_header_native);
	}

	/// <summary>
	/// Initializes a JxlBlendInfo struct to default values.
	/// For forwards-compatibility, this function has to be called before values
	/// are assigned to the struct fields.
	/// </summary>
	/// <param name="blend_info">blending info. Object owned by the caller.</param>
	[SkipLocalsInit]
	public unsafe static void JxlEncoderInitBlendInfo(ref JxlBlendInfo blend_info)
	{
		fixed (JxlBlendInfo* _blend_info_native = &blend_info)
		{
			__PInvoke(_blend_info_native);
		}
		[DllImport("jxl", EntryPoint = "JxlEncoderInitBlendInfo", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlBlendInfo* __blend_info_native);
	}

	/// <summary>
	/// Sets the global metadata of the image encoded by this encoder.
	///
	/// If the JxlBasicInfo contains information of extra channels beyond an
	/// alpha channel, then JxlEncoderSetExtraChannelInfo must be called between
	/// JxlEncoderSetBasicInfo and JxlEncoderAddImageFrame. In order to
	/// indicate extra channels, the value of `info.num_extra_channels` should be set
	/// to the number of extra channels, also counting the alpha channel if present.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="info">global image metadata. Object owned by the caller and its
	/// contents are copied internally.</param>
	/// <returns>JXL_ENC_SUCCESS if the operation was successful,
	/// JXL_ENC_ERROR otherwise</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetBasicInfo(JxlEncoderPtr enc, in JxlBasicInfo info)
	{
		JxlEncoderStatus result;
		fixed (JxlBasicInfo* _info_native = &info)
		{
			result = __PInvoke(enc, _info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetBasicInfo", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, JxlBasicInfo* __info_native);
	}

	/// <summary>
	/// Sets the upsampling method the decoder will use in case there are frames
	/// with JXL_ENC_FRAME_SETTING_RESAMPLING set. This is useful in combination
	/// with the JXL_ENC_FRAME_SETTING_ALREADY_DOWNSAMPLED option, to control
	/// the type of upsampling that will be used.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="factor">upsampling factor to configure (1, 2, 4 or 8; for 1 this
	/// function has no effect at all)</param>
	/// <param name="mode">upsampling mode to use for this upsampling:
	/// -1: default (good for photographic images, no signaling overhead)
	/// 0: nearest neighbor (good for pixel art)
	/// 1: 'pixel dots' (same as NN for 2x, diamond-shaped 'pixel dots' for 4x/8x)</param>
	/// <returns>JXL_ENC_SUCCESS if the operation was successful,
	/// JXL_ENC_ERROR otherwise</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetUpsamplingMode(JxlEncoderPtr enc, long factor, long mode);

	/// <summary>
	/// Initializes a JxlExtraChannelInfo struct to default values.
	/// For forwards-compatibility, this function has to be called before values
	/// are assigned to the struct fields.
	/// The default values correspond to an 8-bit channel of the provided type.
	/// </summary>
	/// <param name="type">type of the extra channel.</param>
	/// <param name="info">global extra channel metadata. Object owned by the caller and its
	/// contents are copied internally.</param>
	[SkipLocalsInit]
	public unsafe static void JxlEncoderInitExtraChannelInfo(JxlExtraChannelType type, ref JxlExtraChannelInfo info)
	{
		fixed (JxlExtraChannelInfo* _info_native = &info)
		{
			__PInvoke(type, _info_native);
		}
		[DllImport("jxl", EntryPoint = "JxlEncoderInitExtraChannelInfo", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlExtraChannelType __type_native, JxlExtraChannelInfo* __info_native);
	}

	/// <summary>
	/// Sets information for the extra channel at the given index. The index
	/// must be smaller than num_extra_channels in the associated JxlBasicInfo.
	/// </summary>
	/// <param name="enc">encoder object</param>
	/// <param name="index">index of the extra channel to set.</param>
	/// <param name="info">global extra channel metadata. Object owned by the caller and its
	/// contents are copied internally.</param>
	/// <returns>JXL_ENC_SUCCESS on success, JXL_ENC_ERROR on error</returns>
	[SkipLocalsInit]
	public unsafe static JxlEncoderStatus JxlEncoderSetExtraChannelInfo(JxlEncoderPtr enc, nuint index, in JxlExtraChannelInfo info)
	{
		JxlEncoderStatus result;
		fixed (JxlExtraChannelInfo* _info_native = &info)
		{
			result = __PInvoke(enc, index, _info_native);
		}
		return result;
		[DllImport("jxl", EntryPoint = "JxlEncoderSetExtraChannelInfo", ExactSpelling = true)]
		unsafe static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, nuint __index_native, JxlExtraChannelInfo* __info_native);
	}

	/// <summary>
	/// Sets the name for the extra channel at the given index in UTF-8. The index
	/// must be smaller than the num_extra_channels in the associated
	/// <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" />.
	/// </summary>
	/// <param name="enc">encoder object</param>
	/// <param name="index">index of the extra channel to set.</param>
	/// <param name="name">buffer with the name of the extra channel.</param>
	/// <param name="size">size of the name buffer in bytes, not counting the terminating character.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> on success, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> on error</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetExtraChannelName(JxlEncoderPtr enc, nuint index, nint name, nuint size);

	/// <summary>
	/// Sets a frame-specific option of integer type to the encoder options.
	/// The <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingId" /> argument determines which option is set.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="option">ID of the option to set.</param>
	/// <param name="value">Integer value to set for this option.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> in case of an error, such as invalid or unknown option id, or
	/// invalid integer value for the given option. If an error is returned, the
	/// state of the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" /> object is still valid and is the same as before
	/// this function was called.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderFrameSettingsSetOption(JxlEncoderFrameSettingsPtr frame_settings, JxlEncoderFrameSettingId option, long value);

	/// <summary>
	/// Sets a frame-specific option of float type to the encoder options.
	/// The <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingId" /> argument determines which option is set.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="option">ID of the option to set.</param>
	/// <param name="value">Float value to set for this option.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> in case of an error, such as invalid or unknown option id, or
	/// invalid integer value for the given option. If an error is returned, the
	/// state of the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" /> object is still valid and is the same as before
	/// this function was called.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderFrameSettingsSetFloatOption(JxlEncoderFrameSettingsPtr frame_settings, JxlEncoderFrameSettingId option, float value);

	/// <summary>
	/// Forces the encoder to use the box-based container format (BMFF) even
	/// when not necessary.
	/// <para>
	/// When using <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderUseBoxes(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" />, <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderStoreJPEGMetadata(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Boolean)" /> or
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetCodestreamLevel(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Int32)" /> with level 10, the encoder will automatically
	/// also use the container format, it is not necessary to use
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderUseContainer(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Boolean)" /> for those use cases.
	/// </para>
	/// <para>
	/// By default this setting is disabled.
	/// </para>
	/// <para>
	/// This setting can only be set at the beginning, before encoding starts.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="use_container">true if the encoder should always output the JPEG XL
	/// container format, false to only output it when necessary.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful, <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" />
	/// otherwise.</returns>
	[SkipLocalsInit]
	public static JxlEncoderStatus JxlEncoderUseContainer(JxlEncoderPtr enc, [MarshalAs(UnmanagedType.Bool)] bool use_container)
	{
		int _use_container_native = (use_container ? 1 : 0);
		return __PInvoke(enc, _use_container_native);
		[DllImport("jxl", EntryPoint = "JxlEncoderUseContainer", ExactSpelling = true)]
		static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, int __use_container_native);
	}

	/// <summary>
	/// Configure the encoder to store JPEG reconstruction metadata in the JPEG XL
	/// container.
	/// <para>
	/// If this is set to true and a single JPEG frame is added, it will be
	/// possible to losslessly reconstruct the JPEG codestream.
	/// </para>
	/// <para>
	/// This setting can only be set at the beginning, before encoding starts.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="store_jpeg_metadata">true if the encoder should store JPEG metadata.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlEncoderStatus JxlEncoderStoreJPEGMetadata(JxlEncoderPtr enc, [MarshalAs(UnmanagedType.Bool)] bool store_jpeg_metadata)
	{
		int _store_jpeg_metadata_native = (store_jpeg_metadata ? 1 : 0);
		return __PInvoke(enc, _store_jpeg_metadata_native);
		[DllImport("jxl", EntryPoint = "JxlEncoderStoreJPEGMetadata", ExactSpelling = true)]
		static extern JxlEncoderStatus __PInvoke(JxlEncoderPtr __enc_native, int __store_jpeg_metadata_native);
	}

	/// <summary>
	/// Sets the feature level of the JPEG XL codestream. Valid values are 5 and
	/// 10, or -1 (to choose automatically). Using the minimum required level, or
	/// level 5 in most cases, is recommended for compatibility with all decoders.
	/// <para>
	/// Level 5: for end-user image delivery, this level is the most widely
	/// supported level by image decoders and the recommended level to use unless a
	/// level 10 feature is absolutely necessary. Supports a maximum resolution
	/// 268435456 pixels total with a maximum width or height of 262144 pixels,
	/// maximum 16-bit color channel depth, maximum 120 frames per second for
	/// animation, maximum ICC color profile size of 4 MiB, it allows all color
	/// models and extra channel types except CMYK and the <see cref="F:Starward.Codec.JpegXL.CodeStream.JxlExtraChannelType.Black" />
	/// extra channel, and a maximum of 4 extra channels in addition to the 3 color
	/// channels. It also sets boundaries to certain internally used coding tools.
	/// </para>
	/// <para>
	/// Level 10: this level removes or increases the bounds of most of the level
	/// 5 limitations, allows CMYK color and up to 32 bits per color channel, but
	/// may be less widely supported.
	/// </para>
	/// <para>
	/// The default value is -1. This means the encoder will automatically choose
	/// between level 5 and level 10 based on what information is inside the
	/// <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" /> structure. Do note that some level 10 features, particularly
	/// those used by animated JPEG XL codestreams, might require level 10, even
	/// though the <see cref="T:Starward.Codec.JpegXL.CodeStream.JxlBasicInfo" /> only suggests level 5. In this case, the level
	/// must be explicitly set to 10, otherwise the encoder will return an error.
	/// The encoder will restrict internal encoding choices to those compatible with
	/// the level setting.
	/// </para>
	/// <para>
	/// This setting can only be set at the beginning, before encoding starts.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="level">the level value to set, must be -1, 5, or 10.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetCodestreamLevel(JxlEncoderPtr enc, int level);

	/// <summary>
	/// Returns the codestream level required to support the currently configured
	/// settings and basic info. This function can only be used at the beginning,
	/// before encoding starts, but after setting basic info.
	/// <para>
	/// This does not support per-frame settings, only global configuration, such as
	/// the image dimensions, that are known at the time of writing the header of
	/// the JPEG XL file.
	/// </para>
	/// <para>
	/// If this returns 5, nothing needs to be done and the codestream can be
	/// compatible with any decoder. If this returns 10,
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetCodestreamLevel(Starward.Codec.JpegXL.Encode.JxlEncoderPtr,System.Int32)" /> has to be used to set the codestream level to
	/// 10, or the encoder can be configured differently to allow using the more
	/// compatible level 5.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <returns>-1 if no level can support the configuration (e.g. image dimensions
	/// larger than even level 10 supports), 5 if level 5 is supported, 10 if setting
	/// the codestream level to 10 is required.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern int JxlEncoderGetRequiredCodestreamLevel(JxlEncoderPtr enc);

	/// <summary>
	/// Enables lossless encoding.
	/// <para>
	/// This is not an option like the others on itself, but rather while enabled it
	/// overrides a set of existing options (such as distance, modular mode and
	/// color transform) that enables bit-for-bit lossless encoding.
	/// </para>
	/// <para>
	/// When disabled, those options are not overridden, but since those options
	/// could still have been manually set to a combination that operates losslessly,
	/// using this function with lossless set to <see langword="false" /> does not
	/// guarantee lossy encoding, though the default set of options is lossy.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="lossless">whether to override options for lossless mode</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise.</returns>
	[SkipLocalsInit]
	public static JxlEncoderStatus JxlEncoderSetFrameLossless(JxlEncoderFrameSettingsPtr frame_settings, [MarshalAs(UnmanagedType.Bool)] bool lossless)
	{
		int _lossless_native = (lossless ? 1 : 0);
		return __PInvoke(frame_settings, _lossless_native);
		[DllImport("jxl", EntryPoint = "JxlEncoderSetFrameLossless", ExactSpelling = true)]
		static extern JxlEncoderStatus __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, int __lossless_native);
	}

	/// <summary>
	/// Sets the distance level for lossy compression: target max butteraugli
	/// distance, lower = higher quality. Range: 0 .. 25.
	/// 0.0 = mathematically lossless (however, use <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameLossless(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.Boolean)" />
	/// instead to use true lossless, as setting distance to 0 alone is not the only
	/// requirement). 1.0 = visually lossless. Recommended range: 0.5 .. 3.0. Default
	/// value: 1.0.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="distance">the distance value to set.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetFrameDistance(JxlEncoderFrameSettingsPtr frame_settings, float distance);

	/// <summary>
	/// Sets the distance level for lossy compression of extra channels.
	/// The distance is as in <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameDistance(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.Single)" /> (lower = higher
	/// quality). If not set, or if set to the special value -1, the distance that
	/// was set with <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameDistance(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.Single)" /> will be used.
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="index">index of the extra channel to set a distance value for.</param>
	/// <param name="distance">the distance value to set.</param>
	/// <returns><see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Success" /> if the operation was successful,
	/// <see cref="F:Starward.Codec.JpegXL.Encode.JxlEncoderStatus.Error" /> otherwise.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderStatus JxlEncoderSetExtraChannelDistance(JxlEncoderFrameSettingsPtr frame_settings, nuint index, float distance);

	/// <summary>
	/// Maps JPEG-style quality factor to distance.
	/// <para>
	/// This function takes in input a JPEG-style quality factor <c>quality</c> and
	/// produces as output a <c>distance</c> value suitable to be used with
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameDistance(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.Single)" /> and <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetExtraChannelDistance(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.UIntPtr,System.Single)" />.
	/// </para>
	/// <para>
	/// The <c>distance</c> value influences the level of compression, with lower values
	/// indicating higher quality:
	/// <list type="bullet">
	/// <item><description>0.0 implies lossless compression (however, note that calling
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderSetFrameLossless(Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr,System.Boolean)" /> is required).</description></item>
	/// <item><description>1.0 represents a visually lossy compression, which is also the default
	/// setting.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// The <c>quality</c> parameter, ranging up to 100, is inversely related to
	/// 'distance':
	/// <list type="bullet">
	/// <item><description>A <c>quality</c> of 100.0 maps to a <c>distance</c> of 0.0 (lossless).</description></item>
	/// <item><description>A <c>quality</c> of 90.0 corresponds to a <c>distance</c> of 1.0.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Recommended Range:
	/// <list type="bullet">
	/// <item><description><c>distance</c>: 0.5 to 3.0.</description></item>
	/// <item><description>corresponding <c>quality</c>: approximately 96 to 68.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Allowed Range:
	/// <list type="bullet">
	/// <item><description><c>distance</c>: 0.0 to 25.0.</description></item>
	/// <item><description>corresponding <c>quality</c>: 100.0 to 0.0.</description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Note: the <c>quality</c> parameter has no consistent psychovisual meaning
	/// across different codecs and libraries. Using the mapping defined by
	/// <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderDistanceFromQuality(System.Single)" /> will result in a visual quality roughly
	/// equivalent to what would be obtained with <c>libjpeg-turbo</c> with the same
	/// <c>quality</c> parameter, but that is by no means guaranteed; do not assume that
	/// the same quality value will result in similar file sizes and image quality
	/// across different codecs.
	/// </para>
	/// </summary>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern float JxlEncoderDistanceFromQuality(float quality);

	/// <summary>
	/// Create a new set of encoder options, with all values initially copied from
	/// the source options, or set to default if source is <see langword="default" />.
	/// <para>
	/// The returned pointer is an opaque struct tied to the encoder and it will be
	/// deallocated by the encoder when <see cref="M:Starward.Codec.JpegXL.Encode.JxlEncoderNativeMethod.JxlEncoderDestroy(Starward.Codec.JpegXL.Encode.JxlEncoderPtr)" /> is called. For
	/// functions taking both a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderPtr" /> and a <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" />,
	/// only <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettingsPtr" /> created with this function for the same
	/// encoder instance can be used.
	/// </para>
	/// </summary>
	/// <param name="enc">encoder object.</param>
	/// <param name="source">source options to copy initial values from, or <see langword="default" /> to get
	/// defaults initialized to defaults.</param>
	/// <returns>the opaque struct pointer identifying a new set of encoder options.</returns>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern JxlEncoderFrameSettingsPtr JxlEncoderFrameSettingsCreate(JxlEncoderPtr enc, JxlEncoderFrameSettingsPtr source = default(JxlEncoderFrameSettingsPtr));

	/// <summary>
	/// Sets a color encoding to be sRGB.
	/// </summary>
	/// <param name="color_encoding">color encoding instance.</param>
	/// <param name="is_gray">whether the color encoding should be gray scale or color.</param>
	[SkipLocalsInit]
	public unsafe static void JxlColorEncodingSetToSRGB(ref JxlColorEncoding color_encoding, [MarshalAs(UnmanagedType.Bool)] bool is_gray)
	{
		int _is_gray_native = (is_gray ? 1 : 0);
		fixed (JxlColorEncoding* _color_encoding_native = &color_encoding)
		{
			__PInvoke(_color_encoding_native, _is_gray_native);
		}
		[DllImport("jxl", EntryPoint = "JxlColorEncodingSetToSRGB", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlColorEncoding* __color_encoding_native, int __is_gray_native);
	}

	/// <summary>
	/// Sets a color encoding to be linear sRGB.
	/// </summary>
	/// <param name="color_encoding">color encoding instance.</param>
	/// <param name="is_gray">whether the color encoding should be gray scale or color.</param>
	[SkipLocalsInit]
	public unsafe static void JxlColorEncodingSetToLinearSRGB(ref JxlColorEncoding color_encoding, [MarshalAs(UnmanagedType.Bool)] bool is_gray)
	{
		int _is_gray_native = (is_gray ? 1 : 0);
		fixed (JxlColorEncoding* _color_encoding_native = &color_encoding)
		{
			__PInvoke(_color_encoding_native, _is_gray_native);
		}
		[DllImport("jxl", EntryPoint = "JxlColorEncodingSetToLinearSRGB", ExactSpelling = true)]
		unsafe static extern void __PInvoke(JxlColorEncoding* __color_encoding_native, int __is_gray_native);
	}

	/// <summary>
	/// Enables usage of expert options.
	///
	/// At the moment, the only expert option is setting an effort value of 11,
	/// which gives the best compression for pixel-lossless modes but is very slow.
	/// </summary>
	/// <param name="enc">encoder object.</param>
	[DllImport("jxl", ExactSpelling = true)]
	public static extern void JxlEncoderAllowExpertOptions(JxlEncoderPtr enc);

	/// <summary>
	/// Sets the given debug image callback that will be used by the encoder to
	/// output various debug images during encoding.
	/// <para>
	/// This only has any effect if the encoder was compiled with the appropriate
	/// debug build flags.
	/// </para>
	/// </summary>
	/// <param name="frame_settings">set of options and metadata for this frame. Also
	/// includes reference to the encoder object.</param>
	/// <param name="callback">used to return the debug image</param>
	/// <param name="opaque">user supplied parameter to the image callback</param>
	[SkipLocalsInit]
	public static void JxlEncoderSetDebugImageCallback(JxlEncoderFrameSettingsPtr frame_settings, JxlDebugImageCallback callback, nint opaque)
	{
		nint _callback_native = ((callback != null) ? Marshal.GetFunctionPointerForDelegate(callback) : 0);
		__PInvoke(frame_settings, _callback_native, opaque);
		GC.KeepAlive(callback);
		[DllImport("jxl", EntryPoint = "JxlEncoderSetDebugImageCallback", ExactSpelling = true)]
		static extern void __PInvoke(JxlEncoderFrameSettingsPtr __frame_settings_native, nint __callback_native, nint __opaque_native);
	}
}
