using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Codec.AVIF;

public class avifDecoderLite : IDisposable
{
	private unsafe avifDecoder* _decoder;

	private GCHandle _dataHandle;

	private bool disposedValue;

	public unsafe uint Width => _decoder->image->width;

	public unsafe uint Height => _decoder->image->height;

	public unsafe uint Depth => _decoder->image->depth;

	public unsafe avifColorPrimaries ColorPrimaries => _decoder->image->colorPrimaries;

	public unsafe avifTransferCharacteristics TransferCharacteristics => _decoder->image->transferCharacteristics;

	public unsafe avifMatrixCoefficients MatrixCoefficients => _decoder->image->matrixCoefficients;

	public unsafe int MaxThreads
	{
		get
		{
			return _decoder->maxThreads;
		}
		set
		{
			_decoder->maxThreads = value;
		}
	}

	public unsafe bool IgnoreExit
	{
		get
		{
			return _decoder->ignoreExif;
		}
		set
		{
			_decoder->ignoreExif = value;
		}
	}

	public unsafe bool IgnoreXMP
	{
		get
		{
			return _decoder->ignoreXMP;
		}
		set
		{
			_decoder->ignoreXMP = value;
		}
	}

	public unsafe uint ImageSizeLimit
	{
		get
		{
			return _decoder->imageSizeLimit;
		}
		set
		{
			_decoder->imageSizeLimit = value;
		}
	}

	public unsafe uint ImageDimensionLimit
	{
		get
		{
			return _decoder->imageDimensionLimit;
		}
		set
		{
			_decoder->imageDimensionLimit = value;
		}
	}

	public unsafe uint ImageCountLimit
	{
		get
		{
			return _decoder->imageCountLimit;
		}
		set
		{
			_decoder->imageCountLimit = value;
		}
	}

	public unsafe avifStrictFlag StrictFlag
	{
		get
		{
			return _decoder->strictFlags;
		}
		set
		{
			_decoder->strictFlags = value;
		}
	}

	public unsafe int ImageCount => _decoder->imageCount;

	public unsafe avifImageTiming ImageTiming => _decoder->imageTiming;

	public unsafe ulong Timescale => _decoder->timescale;

	public unsafe double Duration => _decoder->duration;

	public unsafe ulong DurationInTimescales => _decoder->durationInTimescales;

	public unsafe int RepetitionCount => _decoder->repetitionCount;

	public unsafe bool AlphaPresent => _decoder->alphaPresent;

	internal unsafe avifDecoderLite()
	{
		_decoder = avifNativeMethod.avifDecoderCreate();
		if (_decoder == null)
		{
			throw new avifException("avifDecoderCreate return null.");
		}
		_decoder->maxThreads = Environment.ProcessorCount;
	}

	public static avifDecoderLite Create(byte[] bytes)
	{
		avifDecoderLite avifDecoderLite2 = new avifDecoderLite();
		try
		{
			avifDecoderLite2.CreateInternal(bytes);
			return avifDecoderLite2;
		}
		catch
		{
			avifDecoderLite2.Dispose();
			throw;
		}
	}

	public static async Task<avifDecoderLite> CreateAsync(Stream stream, CancellationToken cancellation = default(CancellationToken))
	{
		byte[] bytes = new byte[stream.Length];
		await stream.ReadExactlyAsync(bytes, cancellation);
		return Create(bytes);
	}

	internal unsafe void CreateInternal(byte[] bytes)
	{
		_dataHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
		avifNativeMethod.avifDecoderSetIOMemory(_decoder, _dataHandle.AddrOfPinnedObject(), (nuint)bytes.Length).ThrowIfFailed("avifDecoderSetIOMemory failed:");
		avifNativeMethod.avifDecoderParse(_decoder).ThrowIfFailed("avifDecoderParse failed:");
	}

	public unsafe ReadOnlySpan<byte> GetIccData()
	{
		if (_decoder->image->icc.Data == 0 || _decoder->image->icc.Size == 0)
		{
			return ReadOnlySpan<byte>.Empty;
		}
		return new ReadOnlySpan<byte>(((IntPtr*)(&_decoder->image->icc.Data))->ToPointer(), (int)_decoder->image->icc.Size);
	}

	public unsafe avifImageWrapper GetNextImage()
	{
		avifNativeMethod.avifDecoderNextImage(_decoder).ThrowIfFailed("avifDecoderNextImage failed:");
		avifImageWrapper avifImageWrapper2 = new avifImageWrapper(_decoder->image);
		avifImageWrapper2.SuppressDispose(value: true);
		return avifImageWrapper2;
	}

	public unsafe avifImageWrapper GetNthImage(uint frameIndex)
	{
		avifNativeMethod.avifDecoderNthImage(_decoder, frameIndex).ThrowIfFailed("avifDecoderNthImage failed:");
		avifImageWrapper avifImageWrapper2 = new avifImageWrapper(_decoder->image);
		avifImageWrapper2.SuppressDispose(value: true);
		return avifImageWrapper2;
	}

	protected unsafe virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (_decoder != null)
			{
				avifNativeMethod.avifDecoderDestroy(_decoder);
				_decoder = null;
			}
			if (_dataHandle.IsAllocated)
			{
				_dataHandle.Free();
			}
			disposedValue = true;
		}
	}

	~avifDecoderLite()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
