using System;
using System.IO;
using System.Runtime.InteropServices;
using Starward.Codec.JpegXL.CMS;
using Starward.Codec.JpegXL.ParallelRunner;

namespace Starward.Codec.JpegXL.Decode;

[Obsolete("Not finished.", true)]
public class JxlDecoder : IDisposable
{
	private JxlDecoderPtr _decoderPtr;

	private JxlThreadParallelRunnerPtr _parallelRunnerPtr;

	private nint _jxlParallelRunnerFunction;

	private JxlCmsInterface _cmsInterface;

	private bool disposedValue;

	public static Version Version => GetDecoderVersion();

	private static Version GetDecoderVersion()
	{
		uint num = JxlDecoderNativeMethod.JxlDecoderVersion();
		return new Version(build: (int)(num % 1000), minor: (int)(num / 1000 % 1000), major: (int)(num / 1000000));
	}

	public unsafe static JxlSignature CheckSignature(ReadOnlySpan<byte> buffer)
	{
		fixed (byte* buffer2 = buffer)
		{
			return JxlDecoderNativeMethod.JxlSignatureCheck((nint)buffer2, (nuint)buffer.Length);
		}
	}

	public static JxlSignature CheckSignature(Stream stream)
	{
		Span<byte> buffer = stackalloc byte[12];
		return CheckSignature(buffer[..stream.Read(buffer)]);
	}

	public JxlDecoder()
	{
		_decoderPtr = JxlDecoderNativeMethod.JxlDecoderCreate();
		if ((nint)_decoderPtr == IntPtr.Zero)
		{
			throw new JxlDecodeException("Failed to create JxlDecoder.");
		}
		_parallelRunnerPtr = JxlThreadParallelRunnerPtr.GetDefault();
		_jxlParallelRunnerFunction = JxlParallelRunnerNativeMethod.GetJxlThreadParallelRunner();
		_cmsInterface = JxlCmsInterface.GetDefault();
		JxlDecoderNativeMethod.JxlDecoderSetParallelRunner(_decoderPtr, _jxlParallelRunnerFunction, (nint)_parallelRunnerPtr);
		JxlDecoderNativeMethod.JxlDecoderSetCms(_decoderPtr, _cmsInterface);
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if ((nint)_decoderPtr != IntPtr.Zero)
			{
				JxlDecoderNativeMethod.JxlDecoderDestroy(_decoderPtr);
				_decoderPtr = IntPtr.Zero;
			}
			if ((nint)_parallelRunnerPtr != IntPtr.Zero)
			{
				JxlParallelRunnerNativeMethod.JxlThreadParallelRunnerDestroy(_parallelRunnerPtr);
				_parallelRunnerPtr = IntPtr.Zero;
			}
			if (_jxlParallelRunnerFunction != IntPtr.Zero)
			{
				NativeLibrary.Free(_jxlParallelRunnerFunction);
				_jxlParallelRunnerFunction = IntPtr.Zero;
			}
			disposedValue = true;
		}
	}

	~JxlDecoder()
	{
		Dispose(disposing: false);
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
