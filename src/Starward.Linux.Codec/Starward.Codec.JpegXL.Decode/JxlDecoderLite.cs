using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Starward.Codec.JpegXL.CMS;
using Starward.Codec.JpegXL.CodeStream;
using Starward.Codec.JpegXL.ParallelRunner;

namespace Starward.Codec.JpegXL.Decode;

/// <summary>
/// A lightweight JPEG XL decoder.
/// </summary>
public class JxlDecoderLite : IDisposable
{
	/// <summary>
	/// Pointer to the JxlDecoder instance.
	/// </summary>
	private JxlDecoderPtr _decoderPtr;

	/// <summary>
	/// Pointer to the resizable parallel runner.
	/// </summary>
	private JxlResizableParallelRunnerPtr _parallelRunnerPtr;

	/// <summary>
	/// Pointer to the JxlResizableParallelRunner function.
	/// </summary>
	private nint _jxlParallelRunnerFunction;

	/// <summary>
	/// The color management system interface.
	/// </summary>
	private JxlCmsInterface _cmsInterface;

	private GCHandle _pinnedBytes;

	private int _inputBytesLength;

	private JxlBasicInfo _basicInfo;

	private JxlPixelFormat _pixelFormat;

	private JxlColorEncoding _colorEncoding;

	private byte[]? _exifData;

	private GCHandle _pinnedExifData;

	private byte[]? _xmpData;

	private GCHandle _pinnedXmpData;

	private byte[]? _iccData;

	private GCHandle _pinnedIccData;

	/// <summary>
	/// The buffer for the decoded pixels.
	/// </summary>
	private byte[]? _pixelBuffer;

	/// <summary>
	/// GCHandle for the pinned pixel buffer.
	/// </summary>
	private GCHandle _pinnedPixelBuffer;

	private JxlPixelFormat _decodePixelFormat;

	private bool disposedValue;

	/// <summary>
	/// Gets the version of the underlying JxlDecoder library.
	/// </summary>
	public static Version Version => GetDecoderVersion();

	/// <summary>
	/// Gets the width of the image.
	/// </summary>
	public uint Width => _basicInfo.XSize;

	/// <summary>
	/// Gets the height of the image.
	/// </summary>
	public uint Height => _basicInfo.YSize;

	/// <summary>
	/// Gets the color encoding of the image.
	/// </summary>
	public JxlColorEncoding ColorEncoding => _colorEncoding;

	/// <summary>
	/// Gets the pixel format of the image.
	/// </summary>
	public JxlPixelFormat PixelFormat => _pixelFormat;

	/// <summary>
	/// Gets the decoder library version.
	/// </summary>
	/// <returns>The decoder library version.</returns>
	private static Version GetDecoderVersion()
	{
		uint num = JxlDecoderNativeMethod.JxlDecoderVersion();
		return new Version(build: (int)(num % 1000), minor: (int)(num / 1000 % 1000), major: (int)(num / 1000000));
	}

	/// <summary>
	/// Checks the signature of a JPEG XL file.
	/// </summary>
	/// <param name="buffer">The buffer containing the file data.</param>
	/// <returns>The signature check result.</returns>
	public unsafe static JxlSignature CheckSignature(ReadOnlySpan<byte> buffer)
	{
		fixed (byte* buffer2 = buffer)
		{
			return JxlDecoderNativeMethod.JxlSignatureCheck((nint)buffer2, (nuint)buffer.Length);
		}
	}

	/// <summary>
	/// Checks the signature of a JPEG XL file from a stream.
	/// </summary>
	/// <param name="stream">The stream containing the file data.</param>
	/// <returns>The signature check result.</returns>
	public static JxlSignature CheckSignature(Stream stream)
	{
		Span<byte> buffer = stackalloc byte[12];
		return CheckSignature(buffer[..stream.Read(buffer)]);
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Decode.JxlDecodeException">Thrown when the decoder cannot be created.</exception>
	internal JxlDecoderLite()
	{
		_decoderPtr = JxlDecoderNativeMethod.JxlDecoderCreate();
		if ((nint)_decoderPtr == IntPtr.Zero)
		{
			throw new JxlDecodeException("Failed to create JxlDecoder.");
		}
		_parallelRunnerPtr = JxlResizableParallelRunnerPtr.GetDefault();
		_jxlParallelRunnerFunction = JxlParallelRunnerNativeMethod.GetJxlResizableParallelRunner();
		_cmsInterface = JxlCmsInterface.GetDefault();
		JxlDecoderNativeMethod.JxlDecoderSetParallelRunner(_decoderPtr, _jxlParallelRunnerFunction, (nint)_parallelRunnerPtr);
		JxlDecoderNativeMethod.JxlDecoderSetCms(_decoderPtr, _cmsInterface);
	}

	/// <summary>
	/// Creates a new instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class from a byte array.
	/// </summary>
	/// <param name="bytes">The input byte array.</param>
	/// <returns>A new instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class.</returns>
	public static JxlDecoderLite Create(byte[] bytes)
	{
		JxlDecoderLite jxlDecoderLite = new JxlDecoderLite();
		try
		{
			jxlDecoderLite.Initialize(bytes);
			return jxlDecoderLite;
		}
		catch
		{
			jxlDecoderLite.Dispose();
			throw;
		}
	}

	/// <summary>
	/// Creates a new instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class from a stream asynchronously.
	/// </summary>
	/// <param name="stream">The input stream.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A new instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class.</returns>
	public static async Task<JxlDecoderLite> CreateAsync(Stream stream, CancellationToken cancellationToken = default(CancellationToken))
	{
		byte[] bytes = new byte[stream.Length];
		await stream.ReadExactlyAsync(bytes, cancellationToken);
		return Create(bytes);
	}

	/// <summary>
	/// Initializes the decoder with the input byte array.
	/// </summary>
	/// <param name="bytes">The input byte array.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Decode.JxlDecodeException">Thrown when initialization fails.</exception>
	internal void Initialize(byte[] bytes)
	{
		JxlSignature jxlSignature = CheckSignature(bytes);
		if ((uint)jxlSignature <= 1u)
		{
			throw new JxlDecodeException("Invalid JPEG XL signature.");
		}
		if (JxlDecoderNativeMethod.JxlDecoderSubscribeEvents(_decoderPtr, JxlDecoderStatus.BasicInfo | JxlDecoderStatus.ColorEncoding | JxlDecoderStatus.Box | JxlDecoderStatus.BoxComplete) != JxlDecoderStatus.Success)
		{
			throw new JxlDecodeException("Failed to subscribe events.");
		}
		if (JxlDecoderNativeMethod.JxlDecoderSetDecompressBoxes(_decoderPtr, decompress: true) != JxlDecoderStatus.Success)
		{
			throw new JxlDecodeException("Failed to set decompress boxes.");
		}
		_pinnedBytes = GCHandle.Alloc(bytes, GCHandleType.Pinned);
		_inputBytesLength = bytes.Length;
		if (JxlDecoderNativeMethod.JxlDecoderSetInput(_decoderPtr, _pinnedBytes.AddrOfPinnedObject(), (nuint)bytes.Length) != JxlDecoderStatus.Success)
		{
			throw new JxlDecodeException("Failed to set input.");
		}
		JxlDecoderNativeMethod.JxlDecoderCloseInput(_decoderPtr);
		ProcessInfo();
	}

	/// <summary>
	/// Processes the input to get basic info and color encoding.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Decode.JxlDecodeException">Thrown when processing fails.</exception>
	/// <exception cref="T:System.NotSupportedException">Thrown when the pixel format is not supported.</exception>
	private void ProcessInfo()
	{
		JxlBoxType type = default;
		bool flag;
		while (true)
		{
			switch (JxlDecoderNativeMethod.JxlDecoderProcessInput(_decoderPtr))
			{
			case JxlDecoderStatus.BasicInfo:
			{
				if (JxlDecoderNativeMethod.JxlDecoderGetBasicInfo(_decoderPtr, ref _basicInfo) != JxlDecoderStatus.Success)
				{
					throw new JxlDecodeException("Failed to get basic info.");
				}
				nuint num_threads = JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerSuggestThreads(_basicInfo.XSize, _basicInfo.YSize);
				JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerSetThreads(_parallelRunnerPtr, num_threads);
				JxlPixelFormat pixelFormat = new JxlPixelFormat
				{
					NumChannels = _basicInfo.NumColorChannels + ((_basicInfo.AlphaBits != 0) ? 1u : 0u)
				};
				uint bitsPerSample = _basicInfo.BitsPerSample;
				uint exponentBitsPerSample = _basicInfo.ExponentBitsPerSample;
				JxlDataType dataType;
				if (bitsPerSample <= 8)
				{
					if (bitsPerSample != 8 || exponentBitsPerSample != 0)
					{
						goto IL_00ea;
					}
					dataType = JxlDataType.UInt8;
				}
				else if (exponentBitsPerSample != 0)
				{
					if (bitsPerSample != 16)
					{
						if (bitsPerSample != 32 || exponentBitsPerSample != 8)
						{
							goto IL_00ea;
						}
						dataType = JxlDataType.Float;
					}
					else
					{
						if (exponentBitsPerSample != 5)
						{
							goto IL_00ea;
						}
						dataType = JxlDataType.Float16;
					}
				}
				else
				{
					dataType = JxlDataType.UInt16;
				}
				pixelFormat.DataType = dataType;
				pixelFormat.Endianness = JxlEndianness.Native;
				pixelFormat.Align = 0u;
				_pixelFormat = pixelFormat;
				continue;
			}
			case JxlDecoderStatus.ColorEncoding:
			{
				JxlDecoderStatus jxlDecoderStatus = JxlDecoderNativeMethod.JxlDecoderGetColorAsEncodedProfile(_decoderPtr, JxlColorProfileTarget.Data, ref _colorEncoding);
				nuint size3 = 0u;
				if (JxlDecoderNativeMethod.JxlDecoderGetICCProfileSize(_decoderPtr, JxlColorProfileTarget.Data, ref size3) == JxlDecoderStatus.Success && size3 != 0)
				{
					_iccData = new byte[size3];
					_pinnedIccData = GCHandle.Alloc(_iccData, GCHandleType.Pinned);
					if (JxlDecoderNativeMethod.JxlDecoderGetColorAsICCProfile(_decoderPtr, JxlColorProfileTarget.Data, _pinnedIccData.AddrOfPinnedObject(), size3) != JxlDecoderStatus.Success)
					{
						_iccData = null;
					}
					_pinnedIccData.Free();
				}
				continue;
			}
			case JxlDecoderStatus.Box:
				if (JxlDecoderNativeMethod.JxlDecoderGetBoxType(_decoderPtr, ref type, decompressed: true) != JxlDecoderStatus.Success)
				{
					throw new JxlDecodeException("Failed to get box type.");
				}
				JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(_decoderPtr);
				if (type == JxlBoxType.Exif)
				{
					ulong size = 0uL;
					if (JxlDecoderNativeMethod.JxlDecoderGetBoxSizeContents(_decoderPtr, ref size) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to get Exif box size.");
					}
					_exifData = new byte[size];
					_pinnedExifData = GCHandle.Alloc(_exifData, GCHandleType.Pinned);
					if (JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(_decoderPtr, _pinnedExifData.AddrOfPinnedObject(), (nuint)size) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to set Exif box buffer.");
					}
				}
				if (type == JxlBoxType.XMP)
				{
					ulong size2 = 0uL;
					if (JxlDecoderNativeMethod.JxlDecoderGetBoxSizeContents(_decoderPtr, ref size2) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to get XMP box size.");
					}
					_xmpData = new byte[size2];
					_pinnedXmpData = GCHandle.Alloc(_xmpData, GCHandleType.Pinned);
					if (JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(_decoderPtr, _pinnedXmpData.AddrOfPinnedObject(), (nuint)size2) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to set XMP box buffer.");
					}
				}
				continue;
			case JxlDecoderStatus.BoxNeedMoreOutput:
			{
				nuint num2 = JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(_decoderPtr);
				if (type == JxlBoxType.Exif)
				{
					int num3 = _exifData.Length - (int)num2;
					_pinnedExifData.Free();
					Array.Resize(ref _exifData, _exifData.Length * 2);
					_pinnedExifData = GCHandle.Alloc(_exifData, GCHandleType.Pinned);
					if (JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(_decoderPtr, _pinnedExifData.AddrOfPinnedObject() + num3, (nuint)(_exifData.Length - num3)) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to set Exif box buffer.");
					}
				}
				if (type == JxlBoxType.XMP)
				{
					int num4 = _xmpData.Length - (int)num2;
					_pinnedXmpData.Free();
					Array.Resize(ref _xmpData, _xmpData.Length * 2);
					_pinnedXmpData = GCHandle.Alloc(_xmpData, GCHandleType.Pinned);
					if (JxlDecoderNativeMethod.JxlDecoderSetBoxBuffer(_decoderPtr, _pinnedXmpData.AddrOfPinnedObject() + num4, (nuint)(_xmpData.Length - num4)) != JxlDecoderStatus.Success)
					{
						throw new JxlDecodeException("Failed to set XMP box buffer.");
					}
				}
				continue;
			}
			case JxlDecoderStatus.BoxComplete:
			{
				nuint num = JxlDecoderNativeMethod.JxlDecoderReleaseBoxBuffer(_decoderPtr);
				if (type == JxlBoxType.Exif && _exifData != null)
				{
					_pinnedExifData.Free();
					Array.Resize(ref _exifData, _exifData.Length - (int)num);
				}
				if (type == JxlBoxType.XMP && _xmpData != null)
				{
					_pinnedXmpData.Free();
					Array.Resize(ref _xmpData, _xmpData.Length - (int)num);
				}
				continue;
			}
			case JxlDecoderStatus.Error:
			case JxlDecoderStatus.NeedMoreInput:
				flag = true;
				break;
			default:
				{
					flag = false;
					break;
				}
				IL_00ea:
				throw new JxlDecodeException($"Unsupported bits per sample: {_basicInfo.BitsPerSample}, exponent bits per sample: {_basicInfo.ExponentBitsPerSample}");
			}
			break;
		}
		if (flag)
		{
			throw new JxlDecodeException("Decoding error.");
		}
	}

	/// <summary>
	///  Exif data as a byte array.
	/// </summary>
	/// <returns></returns>
	public byte[]? GetExifData()
	{
		return _exifData;
	}

	/// <summary>
	/// XMP data as a byte array.
	/// </summary>
	/// <returns></returns>
	public byte[]? GetXMPData()
	{
		return _xmpData;
	}

	/// <summary>
	/// ICC profile data as a byte array.
	/// </summary>
	/// <returns></returns>
	public byte[]? GetICCData()
	{
		return _iccData;
	}

	/// <summary>
	/// Gets the decoded pixel data as a byte array.
	/// </summary>
	/// <returns>The byte array containing the pixel data.</returns>
	/// <exception cref="T:Starward.Codec.JpegXL.Decode.JxlDecodeException">Thrown when the pixel buffer is null after processing.</exception>
	public byte[] GetPixelBytes()
	{
		try
		{
			if (_pixelBuffer != null)
			{
				return _pixelBuffer;
			}
			_decodePixelFormat = PixelFormat;
			ProcessImage();
			if (_pixelBuffer == null)
			{
				throw new JxlDecodeException("Pixel buffer is null.");
			}
			return _pixelBuffer;
		}
		finally
		{
			if (_pinnedPixelBuffer.IsAllocated)
			{
				_pinnedPixelBuffer.Free();
			}
		}
	}

	public byte[] GetPixelBytes(JxlPixelFormat pixelFormat)
	{
		try
		{
			if (_pixelBuffer != null)
			{
				return _pixelBuffer;
			}
			_decodePixelFormat = pixelFormat;
			ProcessImage();
			if (_pixelBuffer == null)
			{
				throw new JxlDecodeException("Pixel buffer is null.");
			}
			return _pixelBuffer;
		}
		finally
		{
			if (_pinnedPixelBuffer.IsAllocated)
			{
				_pinnedPixelBuffer.Free();
			}
		}
	}

	private void Rewind()
	{
		JxlDecoderNativeMethod.JxlDecoderRewind(_decoderPtr);
		JxlDecoderNativeMethod.JxlDecoderSubscribeEvents(_decoderPtr, JxlDecoderStatus.FullImage);
		JxlDecoderNativeMethod.JxlDecoderSetInput(_decoderPtr, _pinnedBytes.AddrOfPinnedObject(), (nuint)_inputBytesLength);
		JxlDecoderNativeMethod.JxlDecoderCloseInput(_decoderPtr);
	}

	/// <summary>
	/// Processes the input to get the full image.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Decode.JxlDecodeException">Thrown when decoding fails.</exception>
	private void ProcessImage()
	{
		Rewind();
		bool flag;
		while (true)
		{
			JxlDecoderStatus jxlDecoderStatus = JxlDecoderNativeMethod.JxlDecoderProcessInput(_decoderPtr);
			if ((jxlDecoderStatus == JxlDecoderStatus.BasicInfo || jxlDecoderStatus == JxlDecoderStatus.ColorEncoding) ? true : false)
			{
				continue;
			}
			switch (jxlDecoderStatus)
			{
			case JxlDecoderStatus.FullImage:
				continue;
			case JxlDecoderStatus.NeedImageOutBuffer:
			{
				nuint size = 0u;
				JxlDecoderNativeMethod.JxlDecoderImageOutBufferSize(_decoderPtr, in _decodePixelFormat, ref size);
				_pixelBuffer = new byte[size];
				_pinnedPixelBuffer = GCHandle.Alloc(_pixelBuffer, GCHandleType.Pinned);
				if (JxlDecoderNativeMethod.JxlDecoderSetImageOutBuffer(_decoderPtr, in _decodePixelFormat, _pinnedPixelBuffer.AddrOfPinnedObject(), size) == JxlDecoderStatus.Success)
				{
					continue;
				}
				_pinnedPixelBuffer.Free();
				_pixelBuffer = null;
				throw new JxlDecodeException("Failed to set image out buffer.");
			}
			case JxlDecoderStatus.Error:
			case JxlDecoderStatus.NeedMoreInput:
				flag = true;
				break;
			default:
				flag = false;
				break;
			case JxlDecoderStatus.Success:
				return;
			}
			break;
		}
		if (flag)
		{
			throw new JxlDecodeException("Decoding error.");
		}
		throw new JxlDecodeException("Unknown decoder error.");
	}

	/// <summary>
	/// Releases the unmanaged resources used by the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> and optionally releases the managed resources.
	/// </summary>
	/// <param name="disposing"><see langword="true" /> to release both managed and unmanaged resources; <see langword="false" /> to release only unmanaged resources.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (disposing)
			{
				_pixelBuffer = null;
				_exifData = null;
				_xmpData = null;
			}
			if ((nint)_decoderPtr != IntPtr.Zero)
			{
				JxlDecoderNativeMethod.JxlDecoderDestroy(_decoderPtr);
				_decoderPtr = IntPtr.Zero;
			}
			if ((nint)_parallelRunnerPtr != IntPtr.Zero)
			{
				JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerDestroy(_parallelRunnerPtr);
				_parallelRunnerPtr = IntPtr.Zero;
			}
			if (_pinnedBytes.IsAllocated)
			{
				_pinnedBytes.Free();
			}
			if (_pinnedExifData.IsAllocated)
			{
				_pinnedExifData.Free();
			}
			if (_pinnedXmpData.IsAllocated)
			{
				_pinnedXmpData.Free();
			}
			disposedValue = true;
		}
	}

	/// <summary>
	/// Finalizes an instance of the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> class.
	/// </summary>
	~JxlDecoderLite()
	{
		Dispose(disposing: false);
	}

	/// <summary>
	/// Releases the unmanaged resources used by the <see cref="T:Starward.Codec.JpegXL.Decode.JxlDecoderLite" /> and optionally releases the managed resources.
	/// </summary>
	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
