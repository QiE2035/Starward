using System;
using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Starward.Codec.AVIF;

public static class avifNativeMethod
{
	private const string LibraryName = "avif";

	[DllImport("avif", ExactSpelling = true)]
	public static extern CString avifVersion();

	[SkipLocalsInit]
	public unsafe static void avifCodecVersionsInternal(Span<byte> buffer)
	{
		fixed (byte* ptr = &SpanMarshaller<byte, byte>.ManagedToUnmanagedIn.GetPinnableReference(buffer))
		{
			void* _buffer_native = ptr;
			__PInvoke((byte*)_buffer_native);
		}
		[DllImport("avif", EntryPoint = "avifCodecVersions", ExactSpelling = true)]
		unsafe static extern void __PInvoke(byte* __buffer_native);
	}

	public unsafe static string? avifCodecVersions()
	{
		Span<byte> buffer = stackalloc byte[256];
		avifCodecVersionsInternal(buffer);
		fixed (byte* ptr = buffer)
		{
			return Marshal.PtrToStringAnsi((nint)ptr) ?? string.Empty;
		}
	}

	[DllImport("avif", ExactSpelling = true)]
	public static extern uint avifLibYUVVersion();

	[DllImport("avif", ExactSpelling = true)]
	public static extern CString avifResultToString(avifResult result);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRWDataRealloc(avifRWData* rw, ulong newSize);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRWDataSet(avifRWData* raw, byte* data, nuint size);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifRWDataFree(avifRWData* raw);

	/// <summary>
	/// Validates the first bytes of the Exif payload and finds the TIFF header offset (up to UINT32_MAX).
	/// </summary>
	/// <param name="exif"></param>
	/// <param name="exifSize"></param>
	/// <param name="offset"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifGetExifTiffHeaderOffset(byte* exif, nuint exifSize, nuint* offset);

	/// <summary>
	/// Returns the offset to the Exif 8-bit orientation value and AVIF_RESULT_OK, or an error.
	/// If the offset is set to exifSize, there was no parsing error but no orientation tag was found.
	/// </summary>
	/// <param name="exif"></param>
	/// <param name="exifSize"></param>
	/// <param name="offset"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifGetExifOrientationOffset(byte* exif, nuint exifSize, nuint* offset);

	/// <summary>
	/// Returns the avifPixelFormatInfo depending on the avifPixelFormat.
	/// When monochrome is AVIF_TRUE, chromaShiftX and chromaShiftY are set to 1 according to the AV1 specification but they should be ignored.
	/// </summary>
	/// <param name="format"></param>
	/// <param name="info"></param>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifGetPixelFormatInfo(avifPixelFormat format, avifPixelFormatInfo* info);

	/// <summary>
	/// outPrimaries: rX, rY, gX, gY, bX, bY, wX, wY
	/// </summary>
	/// <param name="acp"></param>
	/// <param name="outPrimaries">8 float array</param>
	[SkipLocalsInit]
	public unsafe static void avifColorPrimariesGetValues(avifColorPrimaries acp, Span<float> outPrimaries)
	{
		fixed (float* ptr = &SpanMarshaller<float, float>.ManagedToUnmanagedIn.GetPinnableReference(outPrimaries))
		{
			void* _outPrimaries_native = ptr;
			__PInvoke(acp, (float*)_outPrimaries_native);
		}
		[DllImport("avif", EntryPoint = "avifColorPrimariesGetValues", ExactSpelling = true)]
		unsafe static extern void __PInvoke(avifColorPrimaries __acp_native, float* __outPrimaries_native);
	}

	/// <summary>
	///
	/// </summary>
	/// <param name="inPrimaries">8 float array</param>
	/// <param name="outName">char**</param>
	/// <returns></returns>
	[SkipLocalsInit]
	public unsafe static avifColorPrimaries avifColorPrimariesFind(Span<float> inPrimaries, byte** outName)
	{
		avifColorPrimaries result;
		fixed (float* ptr = &SpanMarshaller<float, float>.ManagedToUnmanagedIn.GetPinnableReference(inPrimaries))
		{
			void* _inPrimaries_native = ptr;
			result = __PInvoke((float*)_inPrimaries_native, outName);
		}
		return result;
		[DllImport("avif", EntryPoint = "avifColorPrimariesFind", ExactSpelling = true)]
		unsafe static extern avifColorPrimaries __PInvoke(float* __inPrimaries_native, byte** __outName_native);
	}

	/// <summary>
	/// If the given transfer characteristics can be expressed with a simple gamma value, sets 'gamma'
	/// to that value and returns AVIF_RESULT_OK. Returns an error otherwise.
	/// </summary>
	/// <param name="atc"></param>
	/// <param name="gamma"></param>
	/// <returns></returns>
	[SkipLocalsInit]
	public unsafe static avifResult avifTransferCharacteristicsGetGamma(avifTransferCharacteristics atc, ref float gamma)
	{
		avifResult result;
		fixed (float* _gamma_native = &gamma)
		{
			result = __PInvoke(atc, _gamma_native);
		}
		return result;
		[DllImport("avif", EntryPoint = "avifTransferCharacteristicsGetGamma", ExactSpelling = true)]
		unsafe static extern avifResult __PInvoke(avifTransferCharacteristics __atc_native, float* __gamma_native);
	}

	[DllImport("avif", ExactSpelling = true)]
	public static extern avifTransferCharacteristics avifTransferCharacteristicsFindByGamma(float gamma);

	/// <summary>
	/// Creates an int32/uint32 fraction that is approximately equal to 'v'.
	/// Returns AVIF_FALSE if 'v' is NaN or abs(v) is &gt; INT32_MAX.
	/// </summary>
	/// <param name="value"></param>
	/// <param name="fraction"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifDoubleToSignedFraction(double value, avifSignedFraction* fraction);

	/// <summary>
	/// Creates a uint32/uint32 fraction that is approximately equal to 'v'.
	/// Returns AVIF_FALSE if 'v' is &lt; 0 or &gt; UINT32_MAX or NaN.
	/// </summary>
	/// <param name="value"></param>
	/// <param name="fraction"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifDoubleToUnsignedFraction(double value, avifSignedFraction* fraction);

	/// <summary>
	/// These will return AVIF_FALSE if the resultant values violate any standards, and if so, the output
	/// values are not guaranteed to be complete or correct and should not be used.
	/// </summary>
	/// <param name="cropRect"></param>
	/// <param name="clap"></param>
	/// <param name="imageWidth"></param>
	/// <param name="imageHeight"></param>
	/// <param name="diag"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifCropRectFromCleanApertureBox(avifCropRect* cropRect, avifCleanApertureBox* clap, uint imageWidth, uint imageHeight, avifDiagnostics* diag);

	/// <summary>
	/// These will return AVIF_FALSE if the resultant values violate any standards, and if so, the output
	/// values are not guaranteed to be complete or correct and should not be used.
	/// </summary>
	/// <param name="clap"></param>
	/// <param name="cropRect"></param>
	/// <param name="imageWidth"></param>
	/// <param name="imageHeight"></param>
	/// <param name="diag"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifCleanApertureBoxFromCropRect(avifCleanApertureBox* clap, avifCropRect* cropRect, uint imageWidth, uint imageHeight, avifDiagnostics* diag);

	/// <summary>
	/// If this function returns true, the image must be upsampled from 4:2:0 or 4:2:2 to 4:4:4 before
	/// Clean Aperture values are applied. This can be done by converting the avifImage to RGB using
	/// avifImageYUVToRGB() and only using the cropRect region of the avifRGBImage.
	/// </summary>
	/// <param name="cropRect"></param>
	/// <param name="yuvFormat"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifCropRectRequiresUpsampling(avifCropRect* cropRect, avifPixelFormat yuvFormat);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifCropRectConvertCleanApertureBox(avifCropRect* cropRect, avifCleanApertureBox* clap, uint imageWidth, uint imageHeight, avifPixelFormat yuvFormat, avifDiagnostics* diag);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifCleanApertureBoxConvertCropRect(avifCleanApertureBox* clap, avifCropRect* cropRect, uint imageWidth, uint imageHeight, avifPixelFormat yuvFormat, avifDiagnostics* diag);

	/// <summary>
	/// Allocates a gain map. Returns NULL if a memory allocation failed.
	/// The 'image' field is NULL by default and must be allocated separately.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifGainMap* avifGainMapCreate();

	/// <summary>
	/// Frees a gain map, including the 'image' field if non NULL.
	/// </summary>
	/// <param name="gainMap"></param>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifGainMapDestroy(avifGainMap* gainMap);

	/// <summary>
	/// avifImageCreate() and avifImageCreateEmpty() return NULL if arguments are invalid or if a memory allocation failed.
	/// </summary>
	/// <param name="width"></param>
	/// <param name="height"></param>
	/// <param name="depth"></param>
	/// <param name="yuvFormat"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifImage* avifImageCreate(uint width, uint height, uint depth, avifPixelFormat yuvFormat);

	/// <summary>
	/// avifImageCreate() and avifImageCreateEmpty() return NULL if arguments are invalid or if a memory allocation failed.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifImage* avifImageCreateEmpty();

	/// <summary>
	/// Performs a deep copy of an image, including all metadata and planes, and the gain map metadata/planes if present.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageCreate(avifImage* dstImage, avifImage* srcImage, avifPlanesFlag planes);

	/// <summary>
	/// Performs a shallow copy of a rectangular area of an image. 'dstImage' does not own the planes.
	/// Ignores the gainMap field.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageSetViewRect(avifImage* dstImage, avifImage* srcImage, avifCropRect* rect);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifImageDestroy(avifImage* image);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageSetProfileICC(avifImage* image, nint icc, nuint iccSize);

	/// <summary>
	/// Sets Exif metadata. Attempts to parse the Exif metadata for Exif orientation. Sets
	/// image-&gt;transformFlags, image-&gt;irot and image-&gt;imir if the Exif metadata is parsed successfully,
	/// otherwise leaves image-&gt;transformFlags, image-&gt;irot and image-&gt;imir unchanged.
	/// <para />
	/// Warning: If the Exif payload is set and invalid, avifEncoderWrite() may return AVIF_RESULT_INVALID_EXIF_PAYLOAD.
	/// </summary>
	/// <param name="image"></param>
	/// <param name="exif"></param>
	/// <param name="exifSize"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageSetMetadataExif(avifImage* image, nint exif, nuint exifSize);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageSetMetadataXMP(avifImage* image, nint xmp, nuint xmpSize);

	/// <summary>
	/// Allocate/free/steal planes. These functions ignore the gainMap field.
	/// Ignores any pre-existing planes
	/// </summary>
	/// <param name="image"></param>
	/// <param name="planes"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageAllocatePlanes(avifImage* image, avifPlanesFlag planes);

	/// <summary>
	/// Allocate/free/steal planes. These functions ignore the gainMap field.
	/// Ignores already-freed planes
	/// </summary>
	/// <param name="image"></param>
	/// <param name="planes"></param>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifImageFreePlanes(avifImage* image, avifPlanesFlag planes);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifImageStealPlanes(avifImage* dstImage, avifImage* srcImage, avifPlanesFlag planes);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageAddOpaqueProperty(avifImage* image, FixedArray4<byte> boxtype, nint data, nuint dataSize);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageAddUUIDProperty(avifImage* image, FixedArray16<byte> uuid, nint data, nuint dataSize);

	/// <summary>
	/// Scales the YUV/A planes in-place. dstWidth and dstHeight must both be &lt;= AVIF_DEFAULT_IMAGE_DIMENSION_LIMIT and
	/// dstWidth*dstHeight should be &lt;= AVIF_DEFAULT_IMAGE_SIZE_LIMIT.
	/// </summary>
	/// <param name="image"></param>
	/// <param name="dstWidth"></param>
	/// <param name="dstHeight"></param>
	/// <param name="diag"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageScale(avifImage* image, uint dstWidth, uint dstHeight, avifDiagnostics* diag);

	[DllImport("avif", ExactSpelling = true)]
	public static extern uint avifRGBFormatChannelCount(avifRGBFormat format);

	[DllImport("avif", ExactSpelling = true)]
	public static extern avifBool avifRGBFormatHasAlpha(avifRGBFormat format);

	[DllImport("avif", ExactSpelling = true)]
	public static extern avifBool avifRGBFormatIsGray(avifRGBFormat format);

	/// <summary>
	/// Sets rgb-&gt;width, rgb-&gt;height, and rgb-&gt;depth to image-&gt;width, image-&gt;height, and image-&gt;depth.
	/// Sets rgb-&gt;pixels to NULL and rgb-&gt;rowBytes to 0. Sets the other fields of 'rgb' to default values.
	/// </summary>
	/// <param name="rgb"></param>
	/// <param name="image"></param>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifRGBImageSetDefaults(avifRGBImage* rgb, avifImage* image);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifRGBImagePixelSize(avifRGBImage* rgb);

	/// <summary>
	/// Convenience functions. If you supply your own pixels/rowBytes, you do not need to use these.
	/// </summary>
	/// <param name="rgb"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRGBImageAllocatePixels(avifRGBImage* rgb);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifRGBImageFreePixels(avifRGBImage* rgb);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageRGBToYUV(avifImage* image, avifRGBImage* rgb);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageYUVToRGB(avifImage* image, avifRGBImage* rgb);

	/// <summary>
	/// Premultiply handling functions.
	/// (Un)premultiply is automatically done by the main conversion functions above,
	/// so usually you don't need to call these. They are there for convenience.
	/// </summary>
	/// <param name="rgb"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRGBImagePremultiplyAlpha(avifRGBImage* rgb);

	/// <summary>
	/// Premultiply handling functions.
	/// (Un)premultiply is automatically done by the main conversion functions above,
	/// so usually you don't need to call these. They are there for convenience.
	/// </summary>
	/// <param name="rgb"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRGBImageUnpremultiplyAlpha(avifRGBImage* rgb);

	[DllImport("avif", ExactSpelling = true)]
	public static extern int avifFullToLimitedY(uint depth, int value);

	[DllImport("avif", ExactSpelling = true)]
	public static extern int avifFullToLimitedUV(uint depth, int value);

	[DllImport("avif", ExactSpelling = true)]
	public static extern int avifLimitedToFullY(uint depth, int value);

	[DllImport("avif", ExactSpelling = true)]
	public static extern int avifLimitedToFullUV(uint depth, int value);

	[DllImport("avif", ExactSpelling = true)]
	public static extern CString avifCodecName(avifCodecChoice choice, avifCodecFlag requiredFlags);

	[SkipLocalsInit]
	public unsafe static avifCodecChoice avifCodecChoiceFromName([MarshalAs(UnmanagedType.LPStr)] string name)
	{
		avifCodecChoice avifCodecChoice2 = avifCodecChoice.Auto;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		try
		{
			Span<byte> buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(name, buffer);
			return __PInvoke(managedToUnmanagedIn.ToUnmanaged());
		}
		finally
		{
			managedToUnmanagedIn.Free();
		}
		[DllImport("avif", EntryPoint = "avifCodecChoiceFromName", ExactSpelling = true)]
		unsafe static extern avifCodecChoice __PInvoke(byte* __name_native);
	}

	/// <summary>
	/// Returns NULL if the reader cannot be allocated.
	/// </summary>
	/// <param name="data"></param>
	/// <param name="size"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifIO* avifIOCreateMemoryReader(nint data, nuint size);

	/// <summary>
	/// Returns NULL if the file cannot be opened or if the reader cannot be allocated.
	/// </summary>
	/// <param name="filename"></param>
	/// <returns></returns>
	[SkipLocalsInit]
	public unsafe static avifIO* avifIOCreateFileReader([MarshalAs(UnmanagedType.LPStr)] string filename)
	{
		avifIO* ptr = default;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		try
		{
			Span<byte> buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(filename, buffer);
			return __PInvoke(managedToUnmanagedIn.ToUnmanaged());
		}
		finally
		{
			managedToUnmanagedIn.Free();
		}
		[DllImport("avif", EntryPoint = "avifIOCreateFileReader", ExactSpelling = true)]
		unsafe static extern avifIO* __PInvoke(byte* __filename_native);
	}

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifIODestroy(avifIO* io);

	[DllImport("avif", ExactSpelling = true)]
	public static extern CString avifProgressiveStateToString(avifProgressiveState progressiveState);

	/// <summary>
	/// Creates a decoder initialized with default settings values.
	/// Returns NULL in case of memory allocation failure.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifDecoder* avifDecoderCreate();

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifDecoderDestroy(avifDecoder* decoder);

	/// <summary>
	/// Simple interfaces to decode a single image, independent of the decoder afterwards (decoder may be destroyed).
	/// call avifDecoderSetIO*() first
	/// </summary>
	/// <param name="decoder"></param>
	/// <param name="image"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderRead(avifDecoder* decoder, avifImage* image);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderReadMemory(avifDecoder* decoder, avifImage* image, nint data, nuint size);

	[SkipLocalsInit]
	public unsafe static avifResult avifDecoderReadFile(avifDecoder* decoder, avifImage* image, [MarshalAs(UnmanagedType.LPStr)] string filename)
	{
		byte* ptr = default;
		avifResult avifResult2 = avifResult.OK;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		try
		{
			Span<byte> buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(filename, buffer);
			ptr = managedToUnmanagedIn.ToUnmanaged();
			return __PInvoke(decoder, image, ptr);
		}
		finally
		{
			managedToUnmanagedIn.Free();
		}
		[DllImport("avif", EntryPoint = "avifDecoderReadFile", ExactSpelling = true)]
		unsafe static extern avifResult __PInvoke(avifDecoder* __decoder_native, avifImage* __image_native, byte* __filename_native);
	}

	/// <summary>
	/// Multi-function alternative to avifDecoderRead() for image sequences and gaining direct access
	/// to the decoder's YUV buffers (for performance's sake). Data passed into avifDecoderParse() is NOT
	/// copied, so it must continue to exist until the decoder is destroyed.
	///
	/// Usage / function call order is:
	/// * avifDecoderCreate()
	/// * avifDecoderSetSource() - optional, the default (AVIF_DECODER_SOURCE_AUTO) is usually sufficient
	/// * avifDecoderSetIO*()
	/// * avifDecoderParse()
	/// * avifDecoderNextImage() - in a loop, using decoder-&gt;image after each successful call
	/// * avifDecoderDestroy()
	///
	/// NOTE: Until avifDecoderParse() returns AVIF_RESULT_OK, no data in avifDecoder should
	///       be considered valid, and no queries (such as Keyframe/Timing/MaxExtent) should be made.
	///
	/// You can use avifDecoderReset() any time after a successful call to avifDecoderParse()
	/// to reset the internal decoder back to before the first frame. Calling either
	/// avifDecoderSetSource() or avifDecoderParse() will automatically Reset the decoder.
	///
	/// avifDecoderSetSource() allows you not only to choose whether to parse tracks or
	/// items in a file containing both, but switch between sources without having to
	/// Parse again. Normally AVIF_DECODER_SOURCE_AUTO is enough for the common path.
	/// </summary>
	/// <param name="decoder"></param>
	/// <param name="source"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderSetSource(avifDecoder* decoder, avifDecoderSource source);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifDecoderSetIO(avifDecoder* decoder, avifIO* io);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderSetIOMemory(avifDecoder* decoder, nint data, nuint size);

	[SkipLocalsInit]
	public unsafe static avifResult avifDecoderSetIOFile(avifDecoder* decoder, [MarshalAs(UnmanagedType.LPStr)] string filename)
	{
		byte* ptr = default;
		avifResult avifResult2 = avifResult.OK;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		try
		{
			Span<byte> buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(filename, buffer);
			ptr = managedToUnmanagedIn.ToUnmanaged();
			return __PInvoke(decoder, ptr);
		}
		finally
		{
			managedToUnmanagedIn.Free();
		}
		[DllImport("avif", EntryPoint = "avifDecoderSetIOFile", ExactSpelling = true)]
		unsafe static extern avifResult __PInvoke(avifDecoder* __decoder_native, byte* __filename_native);
	}

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderParse(avifDecoder* decoder);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderNextImage(avifDecoder* decoder);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderNthImage(avifDecoder* decoder, uint frameIndex);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderReset(avifDecoder* decoder);

	/// <summary>
	/// Keyframe information
	/// frameIndex - 0-based, matching avifDecoder-&gt;imageIndex, bound by avifDecoder-&gt;imageCount
	/// "nearest" keyframe means the keyframe prior to this frame index (returns frameIndex if it is a keyframe)
	/// These functions may be used after a successful call (AVIF_RESULT_OK) to avifDecoderParse().
	/// </summary>
	/// <param name="decoder"></param>
	/// <param name="frameIndex"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifDecoderIsKeyframe(avifDecoder* decoder, uint frameIndex);

	/// <summary>
	/// Timing helper - This does not change the current image or invoke the codec (safe to call repeatedly)
	/// This function may be used after a successful call (AVIF_RESULT_OK) to avifDecoderParse().
	/// </summary>
	/// <param name="decoder"></param>
	/// <param name="frameIndex"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifDecoderNearestKeyframe(avifDecoder* decoder, uint frameIndex);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderNthImageTiming(avifDecoder* decoder, uint frameIndex, avifImageTiming* outTiming);

	/// <summary>
	/// When avifDecoderNextImage() or avifDecoderNthImage() returns AVIF_RESULT_WAITING_ON_IO, this
	/// function can be called next to retrieve the number of top rows that can be immediately accessed
	/// from the luma plane of decoder-&gt;image, and alpha if any. The corresponding rows from the chroma planes,
	/// if any, can also be accessed (half rounded up if subsampled, same number of rows otherwise).
	/// If a gain map is present and  (imageContentToDecode &amp; AVIF_IMAGE_CONTENT_GAIN_MAP) is nonzero,
	/// the gain map's planes can also be accessed in the same way.
	/// If the gain map's height is different from the main image, then the number of available gain map
	/// rows is at least:
	/// roundf((float)decoded_row_count / decoder-&gt;image-&gt;height * decoder-&gt;image-&gt;gainMap.image-&gt;height)
	/// When gain map scaling is needed, callers might choose to use a few less rows depending on how many rows
	/// are needed by the scaling algorithm, to avoid the last row(s) changing when more data becomes available.
	/// decoder-&gt;allowIncremental must be set to true before calling avifDecoderNextImage() or
	/// avifDecoderNthImage(). Returns decoder-&gt;image-&gt;height when the last call to avifDecoderNextImage() or
	/// avifDecoderNthImage() returned AVIF_RESULT_OK. Returns 0 in all other cases.
	/// WARNING: Experimental feature.
	/// </summary>
	/// <param name="decoder"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifDecoderDecodedRowCount(avifDecoder* decoder);

	/// <summary>
	/// Streaming data helper - Use this to calculate the maximal AVIF data extent encompassing all AV1
	/// sample data needed to decode the Nth image. The offset will be the earliest offset of all
	/// required AV1 extents for this frame, and the size will create a range including the last byte of
	/// the last AV1 sample needed. Note that this extent may include non-sample data, as a frame's
	/// sample data may be broken into multiple extents and interleaved with other data, or in
	/// non-sequential order. This extent will also encompass all AV1 samples that this frame's sample
	/// depends on to decode (such as samples for reference frames), from the nearest keyframe up to this
	/// Nth frame.
	///
	/// If avifDecoderNthImageMaxExtent() returns AVIF_RESULT_OK and the extent's size is 0 bytes, this
	/// signals that libavif doesn't expect to call avifIO's Read for this frame's decode. This happens if
	/// data for this frame was read as a part of avifDecoderParse() (typically in an idat box inside of
	/// a meta box).
	///
	/// This function may be used after a successful call (AVIF_RESULT_OK) to avifDecoderParse().
	/// </summary>
	/// <param name="decoder"></param>
	/// <param name="frameIndex"></param>
	/// <param name="outExtent"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifDecoderNthImageMaxExtent(avifDecoder* decoder, uint frameIndex, avifExtent* outExtent);

	/// <summary>
	/// Creates an encoder initialized with default settings values.
	/// Returns NULL if a memory allocation failed.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifEncoder* avifEncoderCreate();

	/// <summary>
	/// Encodes and writes a single image to `output`.
	/// On success (AVIF_RESULT_OK), `output` must be freed with avifRWDataFree().
	/// For more complex use cases, see `avifEncoderAddImage()` and `avifEncoderAddImageGrid()` below.
	/// </summary>
	/// <param name="encoder"></param>
	/// <param name="image"></param>
	/// <param name="output"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifEncoderWrite(avifEncoder* encoder, avifImage* image, avifRWData* output);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern void avifEncoderDestroy(avifEncoder* encoder);

	/// <summary>
	/// Multi-function alternative to avifEncoderWrite() for advanced features.
	///
	/// Usage / function call order is:
	/// * avifEncoderCreate()
	/// - Still image:
	///   * avifEncoderAddImage() [exactly once]
	/// - Still image grid:
	///   * avifEncoderAddImageGrid() [exactly once, AVIF_ADD_IMAGE_FLAG_SINGLE is assumed]
	/// - Image sequence (animation):
	///   * Set encoder-&gt;timescale (Hz) correctly
	///   * avifEncoderAddImage() ... [repeatedly; at least once]
	/// - Still layered image:
	///   * Set encoder-&gt;extraLayerCount correctly
	///   * avifEncoderAddImage() ... [exactly encoder-&gt;extraLayerCount+1 times]
	/// - Still layered grid:
	///   * Set encoder-&gt;extraLayerCount correctly
	///   * avifEncoderAddImageGrid() ... [exactly encoder-&gt;extraLayerCount+1 times]
	/// * avifEncoderFinish()
	/// * avifEncoderDestroy()
	///
	/// The image passed to avifEncoderAddImage() or avifEncoderAddImageGrid() is encoded during the
	/// call (which may be slow) and can be freed after the function returns.
	///
	/// durationInTimescales is ignored if AVIF_ADD_IMAGE_FLAG_SINGLE is set in addImageFlags,
	/// or if we are encoding a layered image.
	/// </summary>
	/// <param name="encoder"></param>
	/// <param name="image"></param>
	/// <param name="durationInTimescales"></param>
	/// <param name="addImageFlags"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifEncoderAddImage(avifEncoder* encoder, avifImage* image, ulong durationInTimescales, avifAddImageFlag addImageFlags);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifEncoderAddImageGrid(avifEncoder* encoder, uint gridCols, uint gridRows, avifImage** cellImages, avifAddImageFlag addImageFlags);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifEncoderFinish(avifEncoder* encoder, avifRWData* output);

	/// <summary>
	/// Codec-specific, optional "advanced" tuning settings, in the form of string key/value pairs,
	/// to be consumed by the codec in the next avifEncoderAddImage() call.
	/// See the codec documentation to know if a setting is persistent or applied only to the next frame.
	/// key must be non-NULL, but passing a NULL value will delete the pending key, if it exists.
	/// Setting an incorrect or unknown option for the current codec will cause errors of type
	/// AVIF_RESULT_INVALID_CODEC_SPECIFIC_OPTION from avifEncoderWrite() or avifEncoderAddImage().
	/// </summary>
	[SkipLocalsInit]
	public unsafe static avifResult avifEncoderSetCodecSpecificOption(avifEncoder* encoder, [MarshalAs(UnmanagedType.LPStr)] string key, [MarshalAs(UnmanagedType.LPStr)] string value)
	{
		byte* ptr = default;
		byte* ptr2 = default;
		avifResult avifResult2 = avifResult.OK;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn = default;
		scoped AnsiStringMarshaller.ManagedToUnmanagedIn managedToUnmanagedIn2 = default;
		try
		{
			string managed = value;
			Span<byte> buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn.FromManaged(managed, buffer);
			managed = key;
			buffer = stackalloc byte[AnsiStringMarshaller.ManagedToUnmanagedIn.BufferSize];
			managedToUnmanagedIn2.FromManaged(managed, buffer);
			ptr2 = managedToUnmanagedIn.ToUnmanaged();
			ptr = managedToUnmanagedIn2.ToUnmanaged();
			return __PInvoke(encoder, ptr, ptr2);
		}
		finally
		{
			managedToUnmanagedIn.Free();
			managedToUnmanagedIn2.Free();
		}
		[DllImport("avif", EntryPoint = "avifEncoderSetCodecSpecificOption", ExactSpelling = true)]
		unsafe static extern avifResult __PInvoke(avifEncoder* __encoder_native, byte* __key_native, byte* __value_native);
	}

	/// <summary>
	/// Returns the size in bytes of the AV1 image item containing gain map samples, or 0 if no gain map was encoded.
	/// </summary>
	/// <param name="encoder"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern nuint avifEncoderGetGainMapSizeBytes(avifEncoder* encoder);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifImageUsesU16(avifImage* image);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifImageIsOpaque(avifImage* image);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern byte* avifImagePlane(avifImage* image, int channel);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifImagePlaneRowBytes(avifImage* image, int channel);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifImagePlaneWidth(avifImage* image, int channel);

	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern uint avifImagePlaneHeight(avifImage* image, int channel);

	/// <summary>
	/// Returns AVIF_TRUE if input begins with a valid FileTypeBox (ftyp) that supports
	/// either the brand 'avif' or 'avis' (or both), without performing any allocations.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifBool avifPeekCompatibleFileType(avifROData* input);

	/// <summary>
	/// Performs tone mapping on a base image using the provided gain map.
	/// The HDR headroom is log2 of the ratio of HDR to SDR white brightness of the display to tone map for.
	/// 'toneMappedImage' should have the 'format', 'depth', and 'isFloat' fields set to the desired values.
	/// If non NULL, 'clli' will be filled with the light level information of the tone mapped image.
	/// NOTE: only used in tests for now, might be added to the public API at some point.
	/// </summary>
	/// <param name="baseImage"></param>
	/// <param name="gainMap"></param>
	/// <param name="hdrHeadroom"></param>
	/// <param name="outputColorPrimaries"></param>
	/// <param name="outputTransferCharacteristics"></param>
	/// <param name="toneMappedImage"></param>
	/// <param name="clli"></param>
	/// <param name="diag"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageApplyGainMap(avifImage* baseImage, avifGainMap* gainMap, float hdrHeadroom, avifColorPrimaries outputColorPrimaries, avifTransferCharacteristics outputTransferCharacteristics, avifRGBImage* toneMappedImage, avifContentLightLevelInformationBox* clli, avifDiagnostics* diag);

	/// <summary>
	/// Same as above but takes an avifRGBImage as input instead of avifImage.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRGBImageApplyGainMap(avifRGBImage* baseImage, avifColorPrimaries baseColorPrimaries, avifTransferCharacteristics baseTransferCharacteristics, avifGainMap* gainMap, float hdrHeadroom, avifColorPrimaries outputColorPrimaries, avifTransferCharacteristics outputTransferCharacteristics, avifRGBImage* toneMappedImage, avifContentLightLevelInformationBox* clli, avifDiagnostics* diag);

	/// <summary>
	/// Computes a gain map between two images: a base image and an alternate image.
	/// Both images should have the same width and height, and use the same color
	/// primaries. TODO(maryla): allow different primaries.
	/// gainMap-&gt;image should be initialized with avifImageCreate(), with the width,
	/// height, depth and yuvFormat fields set to the desired output values for the
	/// gain map. All of these fields may differ from the source images.
	/// </summary>
	/// <param name="baseRgbImage"></param>
	/// <param name="baseColorPrimaries"></param>
	/// <param name="baseTransferCharacteristics"></param>
	/// <param name="altRgbImage"></param>
	/// <param name="altColorPrimaries"></param>
	/// <param name="altTransferCharacteristics"></param>
	/// <param name="gainMap"></param>
	/// <param name="diag"></param>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifRGBImageComputeGainMap(avifRGBImage* baseRgbImage, avifColorPrimaries baseColorPrimaries, avifTransferCharacteristics baseTransferCharacteristics, avifRGBImage* altRgbImage, avifColorPrimaries altColorPrimaries, avifTransferCharacteristics altTransferCharacteristics, avifGainMap* gainMap, avifDiagnostics* diag);

	/// <summary>
	/// Convenience function. Same as above but takes avifImage images as input
	/// instead of avifRGBImage. Gain map computation is performed in RGB space so
	/// the images are converted to RGB first.
	/// </summary>
	/// <returns></returns>
	[DllImport("avif", ExactSpelling = true)]
	public unsafe static extern avifResult avifImageComputeGainMap(avifImage* baseImage, avifImage* altImage, avifGainMap* gainMap, avifDiagnostics* diag);
}
