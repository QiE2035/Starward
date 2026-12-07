using System;

namespace Starward.Codec.AVIF;

public class avifEncoderLite : IDisposable
{
	private unsafe avifEncoder* _encoder;

	private avifRWData _rwData;

	private bool disposedValue;

	public unsafe int MaxThreads
	{
		get
		{
			return _encoder->maxThreads;
		}
		set
		{
			_encoder->maxThreads = value;
		}
	}

	public unsafe int Speed
	{
		get
		{
			return _encoder->speed;
		}
		set
		{
			_encoder->speed = value;
		}
	}

	public unsafe int Quality
	{
		get
		{
			return _encoder->quality;
		}
		set
		{
			_encoder->quality = value;
		}
	}

	public unsafe int QualityAlpha
	{
		get
		{
			return _encoder->qualityAlpha;
		}
		set
		{
			_encoder->qualityAlpha = value;
		}
	}

	public unsafe int KeyframeInterval
	{
		get
		{
			return _encoder->keyframeInterval;
		}
		set
		{
			_encoder->keyframeInterval = value;
		}
	}

	public unsafe ulong Timescale
	{
		get
		{
			return _encoder->timescale;
		}
		set
		{
			_encoder->timescale = value;
		}
	}

	public unsafe int RepetitionCount
	{
		get
		{
			return _encoder->repetitionCount;
		}
		set
		{
			_encoder->repetitionCount = value;
		}
	}

	public unsafe avifEncoderLite()
	{
		_encoder = avifNativeMethod.avifEncoderCreate();
		if (_encoder == null)
		{
			throw new avifException("avifEncoderCreate return null.");
		}
		_encoder->maxThreads = Environment.ProcessorCount;
		_encoder->speed = 6;
		_encoder->quality = 90;
		_encoder->qualityAlpha = 90;
		_encoder->autoTiling = true;
	}

	public unsafe void AddImage(avifImageWrapper image, ulong durationInTimescales, avifAddImageFlag addImageFlag)
	{
		avifNativeMethod.avifEncoderAddImage(_encoder, image._image, 1uL, addImageFlag).ThrowIfFailed("avifEncoderAddImage failed:");
	}

	public unsafe ReadOnlySpan<byte> Encode()
	{
		fixed (avifRWData* rwData = &_rwData)
		{
			avifNativeMethod.avifEncoderFinish(_encoder, rwData).ThrowIfFailed("Encode failed:");
		}
		return _rwData.AsSpan();
	}

	protected unsafe virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (_encoder != null)
			{
				avifNativeMethod.avifEncoderDestroy(_encoder);
				_encoder = null;
			}
			fixed (avifRWData* rwData = &_rwData)
			{
				avifNativeMethod.avifRWDataFree(rwData);
			}
			disposedValue = true;
		}
	}

	~avifEncoderLite()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
