using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Codec.AVIF;

public class avifRGBImageWrapper : IDisposable
{
	internal avifRGBImage _rgbImage;

	private GCHandle _dataHandle;

	private bool disposedValue;

	public uint Width => _rgbImage.width;

	public uint Height => _rgbImage.height;

	public uint Depth => _rgbImage.depth;

	public avifRGBFormat Format => _rgbImage.format;

	public int MaxThreads
	{
		get
		{
			return _rgbImage.maxThreads;
		}
		set
		{
			_rgbImage.maxThreads = value;
		}
	}

	public bool AlplhaPremultiplied
	{
		get
		{
			return _rgbImage.alphaPremultiplied;
		}
		set
		{
			_rgbImage.alphaPremultiplied = value;
		}
	}

	public avifChromaUpsampling ChromaUpsampling
	{
		get
		{
			return _rgbImage.chromaUpsampling;
		}
		set
		{
			_rgbImage.chromaUpsampling = value;
		}
	}

	public avifChromaDownsampling ChromaDownsampling
	{
		get
		{
			return _rgbImage.chromaDownsampling;
		}
		set
		{
			_rgbImage.chromaDownsampling = value;
		}
	}

	public bool AvoidLibYUV
	{
		get
		{
			return _rgbImage.avoidLibYUV;
		}
		set
		{
			_rgbImage.avoidLibYUV = value;
		}
	}

	public bool IgnoreAlpha
	{
		get
		{
			return _rgbImage.ignoreAlpha;
		}
		set
		{
			_rgbImage.ignoreAlpha = value;
		}
	}

	public bool IsFloat
	{
		get
		{
			return _rgbImage.isFloat;
		}
		set
		{
			_rgbImage.isFloat = value;
		}
	}

	public avifRGBImageWrapper(uint width, uint height, uint depth, avifRGBFormat format)
	{
		_rgbImage = default;
		_rgbImage.width = width;
		_rgbImage.height = height;
		_rgbImage.depth = depth;
		_rgbImage.format = format;
		_rgbImage.maxThreads = Environment.ProcessorCount;
		_rgbImage.rowBytes = (uint)((int)width * ((depth <= 8) ? 1 : 2)) * avifNativeMethod.avifRGBFormatChannelCount(format);
	}

	public avifRGBImageWrapper(avifRGBImage rgbImage)
	{
		_rgbImage = rgbImage;
		_rgbImage.maxThreads = Environment.ProcessorCount;
	}

	public void SetPixelBytes(byte[] bytes)
	{
		if (_dataHandle.IsAllocated)
		{
			_dataHandle.Free();
		}
		_dataHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
		_rgbImage.pixels = _dataHandle.AddrOfPinnedObject();
	}

	public ReadOnlySpan<byte> GetPixelBytes()
	{
		return _rgbImage.GetPixelBytes();
	}

	protected unsafe virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (_dataHandle.IsAllocated)
			{
				_dataHandle.Free();
			}
			else
			{
				avifNativeMethod.avifRGBImageFreePixels((avifRGBImage*)Unsafe.AsPointer(in _rgbImage));
			}
			disposedValue = true;
		}
	}

	~avifRGBImageWrapper()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
