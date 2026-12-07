using System;

namespace Starward.Codec.UltraHdr;

/// <summary>
/// <para>
/// After initializing the decoder context, call this function to submit data for decoding.  
/// If the call is successful, the decoded output is stored internally and can be accessed  
/// via uhdr_get_decoded_image().
/// </para>
///
/// <para>The basic usage of the uhdr decoder is as follows:</para>
/// <para>
/// - The program registers input images to the decoder using:<br />
///   - uhdr_dec_set_image(ctxt, img)<br />
/// - The program overrides the default settings using uhdr_dec_set_*() functions:<br />
///   - uhdr_dec_set_out_img_format()<br />
///   - uhdr_dec_set_out_color_transfer()<br />
///   - uhdr_dec_set_out_max_display_boost()<br />
///   - uhdr_enable_gpu_acceleration()<br />
/// - The program calls uhdr_decode() to decode the UltraHDR stream. This starts decoding  
///   the base image and gain map image, which are combined to produce the final rendition image.<br />
/// - The program accesses the decoded output using uhdr_get_decoded_image().<br />
/// - The program finishes decoding with uhdr_release_decoder().
/// </para>
/// </summary>
public class UhdrDecoder : UhdrCodec, IDisposable
{
	private bool disposedValue;

	protected UhdrDecoderPtr _decodePtr => _codecPtr;

	/// <summary>
	/// Image width in pixels
	/// </summary>
	public int ImageWidth { get; private set; }

	/// <summary>
	/// Image height in pixels
	/// </summary>
	public int ImageHeight { get; private set; }

	/// <summary>
	/// Gainmap image width in pixels
	/// </summary>
	public int GainmapWidth { get; private set; }

	/// <summary>
	/// Gainmap image height in pixels
	/// </summary>
	public int GainmapHeight { get; private set; }

	public UhdrDecoder()
	{
		_codecPtr = (nint)UhdrNativeMethod.uhdr_create_decoder();
		if ((nint)_decodePtr == IntPtr.Zero)
		{
			throw new UhdrException(UhdrCodecError.Error, "Failed to create UHDR decoder.");
		}
	}

	/// <summary>
	/// Creates a new instance of the <see cref="T:Starward.Codec.UltraHdr.UhdrDecoder" /> class and initializes it with the specified compressed image data.
	/// </summary>
	/// <param name="bytes">A read-only span of bytes representing the image data to be decoded. This span must contain valid image data.</param>
	/// <returns>A <see cref="T:Starward.Codec.UltraHdr.UhdrDecoder" /> instance initialized with the provided image data.</returns>
	public static UhdrDecoder Create(ReadOnlySpan<byte> bytes, bool skipProbe = false)
	{
		UhdrDecoder uhdrDecoder = new UhdrDecoder();
		uhdrDecoder.SetImage(bytes);
		if (!skipProbe)
		{
			uhdrDecoder.Probe();
		}
		return uhdrDecoder;
	}

	/// <summary>
	/// Add compressed image descriptor to decoder context. The function goes through all the
	/// fields of the image descriptor and checks for their sanity. If no anomalies are seen then the
	/// image is added to internal list. Repeated calls to this function will replace the old entry with the current.
	/// </summary>
	/// <param name="image">image descriptor</param>
	public void SetImage(UhdrCompressedImage image)
	{
		UhdrNativeMethod.uhdr_dec_set_image(_decodePtr, ref image).ThrowIfError();
	}

	/// <summary>
	/// Add compressed image descriptor to decoder context. The function goes through all the
	/// fields of the image descriptor and checks for their sanity. If no anomalies are seen then the
	/// image is added to internal list. Repeated calls to this function will replace the old entry with the current.
	/// </summary>
	/// <param name="bytes"></param>
	public unsafe void SetImage(ReadOnlySpan<byte> bytes)
	{
		fixed (byte* data = bytes)
		{
			UhdrCompressedImage img = new UhdrCompressedImage
			{
				Data = (nint)data,
				DataSize = (ulong)bytes.Length,
				Capacity = (ulong)bytes.Length,
				ColorGamut = UhdrColorGamut.BT709,
				ColorTransfer = UhdrColorTransfer.Unspecified,
				ColorRange = UhdrColorRange.FullRange
			};
			UhdrNativeMethod.uhdr_dec_set_image(_decodePtr, ref img).ThrowIfError();
		}
	}

	/// <summary>
	/// This function parses the bitstream that is registered with the decoder context and makes
	/// image information available to the client via uhdr_dec_get_() functions. It does not decompress
	/// the image. That is done by uhdr_decode().
	/// </summary>
	public void Probe()
	{
		UhdrNativeMethod.uhdr_dec_probe(_decodePtr).ThrowIfError();
		ImageWidth = GetImageWidth();
		ImageHeight = GetImageHeight();
		GainmapWidth = GetGainmapWidth();
		GainmapHeight = GetGainmapHeight();
	}

	/// <summary>
	/// Get base image width
	/// </summary>
	/// <returns>-1 if probe call is unsuccessful, base image width otherwise</returns>
	private int GetImageWidth()
	{
		return UhdrNativeMethod.uhdr_dec_get_image_width(_decodePtr);
	}

	/// <summary>
	/// Get base image height
	/// </summary>
	/// <returns>-1 if probe call is unsuccessful, base image height otherwise</returns>
	private int GetImageHeight()
	{
		return UhdrNativeMethod.uhdr_dec_get_image_height(_decodePtr);
	}

	/// <summary>
	/// Get gainmap image width
	/// </summary>
	/// <returns>-1 if probe call is unsuccessful, gain map image width otherwise</returns>
	private int GetGainmapWidth()
	{
		return UhdrNativeMethod.uhdr_dec_get_gainmap_width(_decodePtr);
	}

	/// <summary>
	/// Get gainmap image height
	/// </summary>
	/// <returns>-1 if probe call is unsuccessful, gain map image height otherwise</returns>
	private int GetGainmapHeight()
	{
		return UhdrNativeMethod.uhdr_dec_get_gainmap_height(_decodePtr);
	}

	/// <summary>
	/// Get exif information
	/// </summary>
	public ReadOnlySpan<byte> GetExifData()
	{
		UhdrMemoryBlockPtr uhdrMemoryBlockPtr = UhdrNativeMethod.uhdr_dec_get_exif(_decodePtr);
		if (uhdrMemoryBlockPtr.IsNull)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return uhdrMemoryBlockPtr.ToMemoryBlock().AsSpan();
	}

	/// <summary>
	/// Get icc information
	/// </summary>
	/// <returns></returns>
	public ReadOnlySpan<byte> GetIccData()
	{
		UhdrMemoryBlockPtr uhdrMemoryBlockPtr = UhdrNativeMethod.uhdr_dec_get_icc(_decodePtr);
		if (uhdrMemoryBlockPtr.IsNull)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return uhdrMemoryBlockPtr.ToMemoryBlock().AsSpan();
	}

	/// <summary>
	/// Get base image (compressed)
	/// </summary>
	/// <returns></returns>
	public ReadOnlySpan<byte> GetBaseImage()
	{
		UhdrMemoryBlockPtr uhdrMemoryBlockPtr = UhdrNativeMethod.uhdr_dec_get_base_image(_decodePtr);
		if (uhdrMemoryBlockPtr.IsNull)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return uhdrMemoryBlockPtr.ToMemoryBlock().AsSpan();
	}

	/// <summary>
	/// Get gainmap image (compressed)
	/// </summary>
	/// <returns></returns>
	public ReadOnlySpan<byte> GetGainmapImage()
	{
		UhdrMemoryBlockPtr uhdrMemoryBlockPtr = UhdrNativeMethod.uhdr_dec_get_gainmap_image(_decodePtr);
		if (uhdrMemoryBlockPtr.IsNull)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return uhdrMemoryBlockPtr.ToMemoryBlock().AsSpan();
	}

	/// <summary>
	/// Get gain map metadata
	/// </summary>
	/// <returns></returns>
	/// <exception cref="T:Starward.Codec.UltraHdr.UhdrException"></exception>
	public UhdrGainmapMetadata GetGainmapMetadata()
	{
		UhdrGainmapMetadataPtr uhdrGainmapMetadataPtr = UhdrNativeMethod.uhdr_dec_get_gainmap_metadata(_decodePtr);
		if (uhdrGainmapMetadataPtr.IsNull)
		{
			throw new UhdrException(UhdrCodecError.Error, "Failed to get gainmap metadata.");
		}
		return uhdrGainmapMetadataPtr.ToGainmapMetadata();
	}

	/// <summary>
	/// Set output image pixel format.
	/// Supported values are #UHDR_IMG_FMT_64bppRGBAHalfFloat, #UHDR_IMG_FMT_32bppRGBA1010102, #UHDR_IMG_FMT_32bppRGBA8888.
	/// </summary>
	/// <param name="format">output image pixel format</param>
	public void SetOutImagePixelFormat(UhdrPixelFormat format)
	{
		UhdrNativeMethod.uhdr_dec_set_out_img_format(_decodePtr, format).ThrowIfError();
	}

	/// <summary>
	/// Set output image color transfer characteristics. It should be noted that not all
	/// combinations of output color format and output transfer function are supported. #UHDR_CT_SRGB
	/// output color transfer shall be paired with #UHDR_IMG_FMT_32bppRGBA8888 only. #UHDR_CT_HLG,
	/// #UHDR_CT_PQ shall be paired with #UHDR_IMG_FMT_32bppRGBA1010102. #UHDR_CT_LINEAR shall be paired
	/// with #UHDR_IMG_FMT_64bppRGBAHalfFloat.
	/// </summary>
	/// <param name="colorTransfer">output color transfer</param>
	public void SetOutColorTransfer(UhdrColorTransfer colorTransfer)
	{
		UhdrNativeMethod.uhdr_dec_set_out_color_transfer(_decodePtr, colorTransfer).ThrowIfError();
	}

	/// <summary>
	/// Set output display's HDR capacity. Value MUST be in linear scale. This value determines
	/// the weight by which the gain map coefficients are scaled. If no value is configured, no weight is
	/// applied to gainmap image.
	/// </summary>
	/// <param name="displayBoost">hdr capacity of target display. Any real number &gt;= 1.0f</param>
	public void SetOutMaxDisplayBoost(float displayBoost)
	{
		UhdrNativeMethod.uhdr_dec_set_out_max_display_boost(_decodePtr, displayBoost).ThrowIfError();
	}

	/// <summary>
	/// Decode process call.
	/// After initializing the decoder context, call to this function will submit data for decoding. If
	/// the call is successful, the decoded output is stored internally and is accessible via uhdr_get_decoded_image().
	/// </summary>
	public void Decode()
	{
		Probe();
		UhdrNativeMethod.uhdr_decode(_decodePtr).ThrowIfError();
	}

	/// <summary>
	/// Get final rendition image
	/// </summary>
	/// <returns></returns>
	/// <exception cref="T:Starward.Codec.UltraHdr.UhdrException"></exception>
	public UhdrRawImage GetDecodedImage()
	{
		UhdrRawImagePtr uhdrRawImagePtr = UhdrNativeMethod.uhdr_get_decoded_image(_decodePtr);
		if (uhdrRawImagePtr.IsNull)
		{
			throw new UhdrException(UhdrCodecError.Error, "Failed to get decoded image.");
		}
		return uhdrRawImagePtr.ToRawImage();
	}

	/// <summary>
	/// Get gain map image
	/// </summary>
	/// <returns></returns>
	/// <exception cref="T:Starward.Codec.UltraHdr.UhdrException"></exception>
	public UhdrRawImage GetDecodedGainmapImage()
	{
		UhdrRawImagePtr uhdrRawImagePtr = UhdrNativeMethod.uhdr_get_decoded_gainmap_image(_decodePtr);
		if (uhdrRawImagePtr.IsNull)
		{
			throw new UhdrException(UhdrCodecError.Error, "Failed to get decoded gainmap image.");
		}
		return uhdrRawImagePtr.ToRawImage();
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			UhdrNativeMethod.uhdr_release_decoder(_codecPtr);
			_codecPtr = IntPtr.Zero;
			disposedValue = true;
		}
	}

	~UhdrDecoder()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
