using System;

namespace Starward.Codec.AVIF;

public class avifImageWrapper : IDisposable
{
	internal unsafe avifImage* _image;

	private bool disposedValue;

	public unsafe uint Width => _image->width;

	public unsafe uint Height => _image->height;

	public unsafe uint Depth => _image->depth;

	public unsafe avifPixelFormat YUVFormat => _image->yuvFormat;

	public unsafe avifColorPrimaries ColorPrimaries
	{
		get
		{
			return _image->colorPrimaries;
		}
		set
		{
			_image->colorPrimaries = value;
		}
	}

	public unsafe avifTransferCharacteristics TransferCharacteristics
	{
		get
		{
			return _image->transferCharacteristics;
		}
		set
		{
			_image->transferCharacteristics = value;
		}
	}

	public unsafe avifMatrixCoefficients MatrixCoefficients
	{
		get
		{
			return _image->matrixCoefficients;
		}
		set
		{
			_image->matrixCoefficients = value;
		}
	}

	public unsafe avifImageWrapper(uint width, uint height, uint depth, avifPixelFormat format)
	{
		_image = avifNativeMethod.avifImageCreate(width, height, depth, format);
		if (_image == null)
		{
			throw new avifException("avifImageCreate return null.");
		}
		_image->colorPrimaries = avifColorPrimaries.BT709;
		_image->transferCharacteristics = avifTransferCharacteristics.SRGB;
		_image->matrixCoefficients = avifMatrixCoefficients.BT709;
		_image->yuvRange = avifRange.Full;
	}

	internal unsafe avifImageWrapper(avifImage* image)
	{
		_image = image;
	}

	public unsafe void FromRGBImage(avifRGBImageWrapper rgbImage)
	{
		fixed (avifRGBImage* rgbImage2 = &rgbImage._rgbImage)
		{
			avifNativeMethod.avifImageRGBToYUV(_image, rgbImage2).ThrowIfFailed("avifImageRGBToYUV failed:");
		}
	}

	public unsafe avifRGBImageWrapper ToRGBImage(uint depth, avifRGBFormat format)
	{
		avifRGBImage rgbImage = default;
		try
		{
			avifNativeMethod.avifRGBImageSetDefaults(&rgbImage, _image);
			if (depth < rgbImage.depth)
			{
				throw new ArgumentOutOfRangeException("depth", "Set depth must be greater than or equal to image depth.");
			}
			rgbImage.depth = depth;
			rgbImage.format = format;
			avifNativeMethod.avifRGBImageAllocatePixels(&rgbImage).ThrowIfFailed("avifRGBImageAllocatePixels failed:");
			rgbImage.maxThreads = Environment.ProcessorCount;
			avifNativeMethod.avifImageYUVToRGB(_image, &rgbImage).ThrowIfFailed("avifImageYUVToRGB failed:");
			return new avifRGBImageWrapper(rgbImage);
		}
		catch
		{
			avifNativeMethod.avifRGBImageFreePixels(&rgbImage);
			throw;
		}
	}

	public unsafe void SetMaxCLL(ushort maxCLL, ushort maxPALL)
	{
		_image->clli.MaxCLL = maxCLL;
		_image->clli.MaxPALL = maxPALL;
	}

	public unsafe void SetProfileICC(ReadOnlySpan<byte> icc)
	{
		fixed (byte* icc2 = icc)
		{
			avifNativeMethod.avifImageSetProfileICC(_image, (nint)icc2, (uint)icc.Length).ThrowIfFailed("Set ICC profile.");
		}
	}

	public unsafe ReadOnlySpan<byte> GetProfileICC()
	{
		if (_image->icc.Data == 0 || _image->icc.Size == 0)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>(((IntPtr*)(&_image->icc.Data))->ToPointer(), (int)_image->icc.Size);
	}

	public unsafe void SetExifMetadata(ReadOnlySpan<byte> exif)
	{
		fixed (byte* exif2 = exif)
		{
			avifNativeMethod.avifImageSetMetadataExif(_image, (nint)exif2, (uint)exif.Length).ThrowIfFailed("Set Exif metadata.");
		}
	}

	public unsafe ReadOnlySpan<byte> GetExifMetadata()
	{
		if (_image->exif.Data == 0 || _image->exif.Size == 0)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>(((IntPtr*)(&_image->exif.Data))->ToPointer(), (int)_image->exif.Size);
	}

	public unsafe void SetXMPMetadata(ReadOnlySpan<byte> xmp)
	{
		fixed (byte* xmp2 = xmp)
		{
			avifNativeMethod.avifImageSetMetadataXMP(_image, (nint)xmp2, (uint)xmp.Length).ThrowIfFailed("Set XMP metadata.");
		}
	}

	public unsafe ReadOnlySpan<byte> GetXMPMetadata()
	{
		if (_image->xmp.Data == 0 || _image->xmp.Size == 0)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>(((IntPtr*)(&_image->xmp.Data))->ToPointer(), (int)_image->xmp.Size);
	}

	internal void SuppressDispose(bool value)
	{
		disposedValue = true;
	}

	protected unsafe virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (_image != null)
			{
				avifNativeMethod.avifImageDestroy(_image);
				_image = null;
			}
			disposedValue = true;
		}
	}

	~avifImageWrapper()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
