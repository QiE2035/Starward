using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Codec.UltraHdr;

public static class UhdrNativeMethod
{
	private const string LibraryName = "uhdr";

	/// <summary>
	/// Create a new encoder instance. The instance is initialized with default settings.
	/// To override the settings use uhdr_enc_set_*().
	/// Returns: null if error allocating memory, else a fresh opaque encoder handle.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrEncoderPtr uhdr_create_encoder();

	/// <summary>
	/// Release encoder instance. Frees all allocated storage associated with encoder instance.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern void uhdr_release_encoder(UhdrEncoderPtr enc);

	/// <summary>
	/// Add raw image descriptor to encoder context. Checks all fields for sanity and adds to internal list.
	/// Repeated calls replace old entry with current.
	/// </summary>
	[SkipLocalsInit]
	public unsafe static UhdrErrorInfo uhdr_enc_set_raw_image(UhdrEncoderPtr enc, ref UhdrRawImage img, UhdrImageLabel intent)
	{
		UhdrErrorInfo result;
		fixed (UhdrRawImage* _img_native = &img)
		{
			result = __PInvoke(enc, _img_native, intent);
		}
		return result;
		[DllImport("uhdr", EntryPoint = "uhdr_enc_set_raw_image", ExactSpelling = true)]
		unsafe static extern UhdrErrorInfo __PInvoke(UhdrEncoderPtr __enc_native, UhdrRawImage* __img_native, UhdrImageLabel __intent_native);
	}

	/// <summary>
	/// Add compressed image descriptor to encoder context. Checks all fields for sanity and adds to internal list.
	/// </summary>
	[SkipLocalsInit]
	public unsafe static UhdrErrorInfo uhdr_enc_set_compressed_image(UhdrEncoderPtr enc, ref UhdrCompressedImage img, UhdrImageLabel intent)
	{
		UhdrErrorInfo result;
		fixed (UhdrCompressedImage* _img_native = &img)
		{
			result = __PInvoke(enc, _img_native, intent);
		}
		return result;
		[DllImport("uhdr", EntryPoint = "uhdr_enc_set_compressed_image", ExactSpelling = true)]
		unsafe static extern UhdrErrorInfo __PInvoke(UhdrEncoderPtr __enc_native, UhdrCompressedImage* __img_native, UhdrImageLabel __intent_native);
	}

	/// <summary>
	/// Add gain map image descriptor and gainmap metadata info to encoder context.
	/// </summary>
	[SkipLocalsInit]
	public unsafe static UhdrErrorInfo uhdr_enc_set_gainmap_image(UhdrEncoderPtr enc, ref UhdrCompressedImage img, ref UhdrGainmapMetadata metadata)
	{
		UhdrErrorInfo result;
		fixed (UhdrGainmapMetadata* _metadata_native = &metadata)
		{
			fixed (UhdrCompressedImage* _img_native = &img)
			{
				result = __PInvoke(enc, _img_native, _metadata_native);
			}
		}
		return result;
		[DllImport("uhdr", EntryPoint = "uhdr_enc_set_gainmap_image", ExactSpelling = true)]
		unsafe static extern UhdrErrorInfo __PInvoke(UhdrEncoderPtr __enc_native, UhdrCompressedImage* __img_native, UhdrGainmapMetadata* __metadata_native);
	}

	/// <summary>
	/// Set quality factor for compressing base image and/or gainmap image. Quality in range [0 - 100].
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_quality(UhdrEncoderPtr enc, int quality, UhdrImageLabel intent);

	/// <summary>
	/// Set Exif data that needs to be inserted in the output compressed stream.
	/// </summary>
	[SkipLocalsInit]
	public unsafe static UhdrErrorInfo uhdr_enc_set_exif_data(UhdrEncoderPtr enc, ref UhdrMemoryBlock exif)
	{
		UhdrErrorInfo result;
		fixed (UhdrMemoryBlock* _exif_native = &exif)
		{
			result = __PInvoke(enc, _exif_native);
		}
		return result;
		[DllImport("uhdr", EntryPoint = "uhdr_enc_set_exif_data", ExactSpelling = true)]
		unsafe static extern UhdrErrorInfo __PInvoke(UhdrEncoderPtr __enc_native, UhdrMemoryBlock* __exif_native);
	}

	/// <summary>
	/// Enable/Disable multi-channel gainmap. 0 - single-channel enabled, otherwise multi-channel.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_using_multi_channel_gainmap(UhdrEncoderPtr enc, int use_multi_channel_gainmap);

	/// <summary>
	/// Set gain map scaling factor. Factor in range (0, 128].
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_gainmap_scale_factor(UhdrEncoderPtr enc, int gainmap_scale_factor);

	/// <summary>
	/// Set encoding gamma of gainmap image. Any positive real number.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_gainmap_gamma(UhdrEncoderPtr enc, float gamma);

	/// <summary>
	/// Set min max content boost. Value MUST be in linear scale.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_min_max_content_boost(UhdrEncoderPtr enc, float min_boost, float max_boost);

	/// <summary>
	/// Set target display peak brightness in nits. Range [203, 10000].
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_target_display_peak_brightness(UhdrEncoderPtr enc, float nits);

	/// <summary>
	/// Set encoding preset. Choose between best performance or best quality.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_preset(UhdrEncoderPtr enc, UhdrEncodePreset preset);

	/// <summary>
	/// Set output image compression format.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enc_set_output_format(UhdrEncoderPtr enc, UhdrImageFormat media_type);

	/// <summary>
	/// Encode process call. Submits data for encoding.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_encode(UhdrEncoderPtr enc);

	/// <summary>
	/// Get encoded ultra hdr stream.
	/// Returns: null if encode process unsuccessful, image descriptor otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrCompressedImagePtr uhdr_get_encoded_stream(UhdrEncoderPtr enc);

	/// <summary>
	/// Reset encoder instance to default state.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern void uhdr_reset_encoder(UhdrEncoderPtr enc);

	/// <summary>
	/// Check if it is a valid ultrahdr image.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern int is_uhdr_image(nint data, int size);

	/// <summary>
	/// Create a new decoder instance. The instance is initialized with default settings.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrDecoderPtr uhdr_create_decoder();

	/// <summary>
	/// Release decoder instance.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern void uhdr_release_decoder(UhdrDecoderPtr dec);

	/// <summary>
	/// Add compressed image descriptor to decoder context.
	/// </summary>
	[SkipLocalsInit]
	public unsafe static UhdrErrorInfo uhdr_dec_set_image(UhdrDecoderPtr dec, ref UhdrCompressedImage img)
	{
		UhdrErrorInfo result;
		fixed (UhdrCompressedImage* _img_native = &img)
		{
			result = __PInvoke(dec, _img_native);
		}
		return result;
		[DllImport("uhdr", EntryPoint = "uhdr_dec_set_image", ExactSpelling = true)]
		unsafe static extern UhdrErrorInfo __PInvoke(UhdrDecoderPtr __dec_native, UhdrCompressedImage* __img_native);
	}

	/// <summary>
	/// Set output image color format.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_dec_set_out_img_format(UhdrDecoderPtr dec, UhdrPixelFormat fmt);

	/// <summary>
	/// Set output image color transfer characteristics.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_dec_set_out_color_transfer(UhdrDecoderPtr dec, UhdrColorTransfer ct);

	/// <summary>
	/// Set output display's HDR capacity. Value &gt;= 1.0f.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_dec_set_out_max_display_boost(UhdrDecoderPtr dec, float display_boost);

	/// <summary>
	/// Parse the bitstream registered with decoder context and make image info available.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_dec_probe(UhdrDecoderPtr dec);

	/// <summary>
	/// Get base image width.
	/// Returns: -1 if probe unsuccessful, width otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern int uhdr_dec_get_image_width(UhdrDecoderPtr dec);

	/// <summary>
	/// Get base image height.
	/// Returns: -1 if probe unsuccessful, height otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern int uhdr_dec_get_image_height(UhdrDecoderPtr dec);

	/// <summary>
	/// Get gainmap image width.
	/// Returns: -1 if probe unsuccessful, width otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern int uhdr_dec_get_gainmap_width(UhdrDecoderPtr dec);

	/// <summary>
	/// Get gainmap image height.
	/// Returns: -1 if probe unsuccessful, height otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern int uhdr_dec_get_gainmap_height(UhdrDecoderPtr dec);

	/// <summary>
	/// Get exif information.
	/// Returns: null if probe unsuccessful, memory block with exif data otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrMemoryBlockPtr uhdr_dec_get_exif(UhdrDecoderPtr dec);

	/// <summary>
	/// Get icc information.
	/// Returns: null if probe unsuccessful, memory block with icc data otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrMemoryBlockPtr uhdr_dec_get_icc(UhdrDecoderPtr dec);

	/// <summary>
	/// Get base image (compressed).
	/// Returns: null if probe unsuccessful, memory block with base image data otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrMemoryBlockPtr uhdr_dec_get_base_image(UhdrDecoderPtr dec);

	/// <summary>
	/// Get gain map image (compressed).
	/// Returns: null if probe unsuccessful, memory block with gainmap image data otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrMemoryBlockPtr uhdr_dec_get_gainmap_image(UhdrDecoderPtr dec);

	/// <summary>
	/// Get gain map metadata.
	/// Returns: null if probe unsuccessful, gainmap metadata descriptor otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrGainmapMetadataPtr uhdr_dec_get_gainmap_metadata(UhdrDecoderPtr dec);

	/// <summary>
	/// Decode process call. Submits data for decoding.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_decode(UhdrDecoderPtr dec);

	/// <summary>
	/// Get final rendition image.
	/// Returns: null if decode unsuccessful, raw image descriptor otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrRawImagePtr uhdr_get_decoded_image(UhdrDecoderPtr dec);

	/// <summary>
	/// Get gain map image.
	/// Returns: null if decode unsuccessful, raw image descriptor otherwise.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrRawImagePtr uhdr_get_decoded_gainmap_image(UhdrDecoderPtr dec);

	/// <summary>
	/// Reset decoder instance to default state.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern void uhdr_reset_decoder(UhdrDecoderPtr dec);

	/// <summary>
	/// Enable/Disable GPU acceleration. Certain operations may be offloaded to GPU.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_enable_gpu_acceleration(nint codec, int enable);

	/// <summary>
	/// Add mirror effect.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_add_effect_mirror(nint codec, UhdrMirrorDirection direction);

	/// <summary>
	/// Add rotate effect. degrees: 90, 180, 270.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_add_effect_rotate(nint codec, int degrees);

	/// <summary>
	/// Add crop effect.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_add_effect_crop(nint codec, int left, int right, int top, int bottom);

	/// <summary>
	/// Add resize effect.
	/// </summary>
	[DllImport("uhdr", ExactSpelling = true)]
	public static extern UhdrErrorInfo uhdr_add_effect_resize(nint codec, int width, int height);
}
