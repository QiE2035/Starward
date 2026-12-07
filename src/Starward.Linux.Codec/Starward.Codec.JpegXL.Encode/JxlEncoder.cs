using System;
using System.IO;
using System.Text;
using Starward.Codec.JpegXL.CMS;
using Starward.Codec.JpegXL.CodeStream;
using Starward.Codec.JpegXL.ParallelRunner;

namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// Main class for Jpeg XL encoding.
/// </summary>
public class JxlEncoder : IDisposable
{
	private JxlEncoderPtr _encoderPtr;

	private JxlResizableParallelRunnerPtr _parallelRunnerPtr;

	private nint _jxlParallelRunnerFunction;

	private JxlCmsInterface _cmsInterface;

	private bool disposedValue;

	/// <summary>
	/// Get the libjxl encoder version
	/// </summary>
	public static Version Version => GetEncoderVersion();

	/// <summary>
	/// Gets or sets the number of threads used by the runner for parallel execution.
	/// </summary>
	public uint RunnerThreads
	{
		get
		{
			return field;
		}
		set
		{
			field = value;
			JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerSetThreads(_parallelRunnerPtr, value);
		}
	}

	/// <summary>
	/// Gets or sets a value indicating whether to encode the image into a container format (e.g., BMFF).
	/// <para>Default is <see langword="false" />.</para>
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set this option.</exception>
	public bool UseContainer
	{
		get;
		set
		{
			if (JxlEncoderNativeMethod.JxlEncoderUseContainer(_encoderPtr, value) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set UseContainer.");
			}
			field = value;
		}
	}

	/// <summary>
	/// Gets or sets the codestream level.
	/// <para>Valid values are -1 (encoder default), 5, or 10.</para>
	/// <para>Default is -1.</para>
	/// </summary>
	/// <exception cref="T:System.ArgumentOutOfRangeException">Thrown if the value is not -1, 5, or 10.</exception>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the level.</exception>
	public int CodeStreamLevel
	{
		get;
		set
		{
			if ((value == -1 || value == 5 || value == 10) ? true : false)
			{
				if (JxlEncoderNativeMethod.JxlEncoderSetCodestreamLevel(_encoderPtr, value) != JxlEncoderStatus.Success)
				{
					throw new JxlEncodeException("Failed to set CodeStreamLevel.");
				}
				field = value;
				return;
			}
			throw new ArgumentOutOfRangeException("CodeStreamLevel", "CodeStreamLevel must be -1, 5 or 10.");
		}
	} = -1;

	/// <summary>
	/// Gets or sets a value indicating whether to store JPEG reconstruction metadata in the codestream.
	/// This is necessary for lossless reconstruction of JPEG files.
	/// <para>Default is <see langword="false" />.</para>
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set this option.</exception>
	public bool StoreJpegMetadata
	{
		get;
		set
		{
			if (JxlEncoderNativeMethod.JxlEncoderStoreJPEGMetadata(_encoderPtr, value) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set StoreJpegMetadata.");
			}
			field = value;
		}
	}

	private static Version GetEncoderVersion()
	{
		uint num = JxlEncoderNativeMethod.JxlEncoderVersion();
		return new Version(build: (int)(num % 1000), minor: (int)(num / 1000 % 1000), major: (int)(num / 1000000));
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoder" /> class.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException"></exception>
	public JxlEncoder()
	{
		_encoderPtr = JxlEncoderNativeMethod.JxlEncoderCreate();
		if ((nint)_encoderPtr == IntPtr.Zero)
		{
			throw new JxlEncodeException("Failed to create JxlEncoder.");
		}
		_parallelRunnerPtr = JxlResizableParallelRunnerPtr.GetDefault();
		_jxlParallelRunnerFunction = JxlParallelRunnerNativeMethod.GetJxlResizableParallelRunner();
		_cmsInterface = JxlCmsInterface.GetDefault();
		JxlEncoderNativeMethod.JxlEncoderSetParallelRunner(_encoderPtr, _jxlParallelRunnerFunction, (nint)_parallelRunnerPtr);
		JxlEncoderNativeMethod.JxlEncoderSetCms(_encoderPtr, _cmsInterface);
		RunnerThreads = (uint)Environment.ProcessorCount;
	}

	/// <summary>
	/// Sets the basic image information for the encoder. This includes image dimensions, bit depth, and other essential metadata.
	/// This is the first step after creating an encoder.
	/// </summary>
	/// <param name="basicInfo">The basic image information.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the basic info.</exception>
	public void SetBasicInfo(in JxlBasicInfo basicInfo)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetBasicInfo(_encoderPtr, in basicInfo) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set basic info.");
		}
		RunnerThreads = JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerSuggestThreads(basicInfo.XSize, basicInfo.YSize);
	}

	/// <summary>
	/// Sets the color encoding information for the image.
	/// </summary>
	/// <param name="colorEncoding">The color encoding information.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the color encoding.</exception>
	public void SetColorEncoding(in JxlColorEncoding colorEncoding)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetColorEncoding(_encoderPtr, in colorEncoding) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set color encoding.");
		}
	}

	/// <summary>
	/// Sets the ICC color profile for the image.
	/// </summary>
	/// <param name="iccProfile">A span containing the raw ICC profile data.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the ICC profile.</exception>
	public unsafe void SetICCProfile(ReadOnlySpan<byte> iccProfile)
	{
		fixed (byte* icc_profile = iccProfile)
		{
			if (JxlEncoderNativeMethod.JxlEncoderSetICCProfile(_encoderPtr, (nint)icc_profile, (nuint)iccProfile.Length) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set ICC profile.");
			}
		}
	}

	/// <summary>
	/// Creates a new <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettings" /> instance for configuring individual frames.
	/// </summary>
	/// <param name="sourceFrame">An optional source frame settings to copy from.</param>
	/// <returns>A new <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettings" /> instance.</returns>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to create the settings object.</exception>
	public JxlEncoderFrameSettings CreateFrameSettings(JxlEncoderFrameSettings? sourceFrame = null)
	{
		JxlEncoderFrameSettingsPtr jxlEncoderFrameSettingsPtr = JxlEncoderNativeMethod.JxlEncoderFrameSettingsCreate(_encoderPtr, sourceFrame?.GetPtr() ?? default(JxlEncoderFrameSettingsPtr));
		if ((nint)jxlEncoderFrameSettingsPtr == IntPtr.Zero)
		{
			throw new JxlEncodeException("Failed to create JxlEncoderFrameSettings.");
		}
		return new JxlEncoderFrameSettings(jxlEncoderFrameSettingsPtr);
	}

	/// <summary>
	/// Sets the information for an extra channel at a specific index.
	/// </summary>
	/// <param name="index">The index of the extra channel.</param>
	/// <param name="extraChannelInfo">The extra channel information.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the info.</exception>
	public void SetExtraChannelInfo(nuint index, in JxlExtraChannelInfo extraChannelInfo)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetExtraChannelInfo(_encoderPtr, index, in extraChannelInfo) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set extra channel info.");
		}
	}

	/// <summary>
	/// Sets the name for an extra channel at a specific index.
	/// </summary>
	/// <param name="index">The index of the extra channel.</param>
	/// <param name="name">The name of the extra channel.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the name.</exception>
	public unsafe void SetExtraChannalName(nuint index, string name)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(name);
		fixed (byte* name2 = bytes)
		{
			if (JxlEncoderNativeMethod.JxlEncoderSetExtraChannelName(_encoderPtr, index, (nint)name2, (nuint)bytes.Length) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set extra channel name.");
			}
		}
	}

	/// <summary>
	/// Adds a metadata box to the container.
	/// <para>This requires <see cref="P:Starward.Codec.JpegXL.Encode.JxlEncoder.UseContainer" /> to be <see langword="true" />.</para>
	/// </summary>
	/// <param name="type">The 4-character box type.</param>
	/// <param name="content">The raw content of the box.</param>
	/// <param name="compressBox">Whether to compress the box content.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to add the box.</exception>
	public unsafe void AddBox(JxlBoxType type, ReadOnlySpan<byte> content, bool compressBox)
	{
		if (JxlEncoderNativeMethod.JxlEncoderUseBoxes(_encoderPtr) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to enable boxes.");
		}
		fixed (byte* contents = content)
		{
			if (JxlEncoderNativeMethod.JxlEncoderAddBox(_encoderPtr, in type, (nint)contents, (nuint)content.Length, compressBox) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to add box.");
			}
		}
	}

	/// <summary>
	/// Enables expert options, which may not be suitable for general use.
	/// </summary>
	public void AllowExpertOptions()
	{
		JxlEncoderNativeMethod.JxlEncoderAllowExpertOptions(_encoderPtr);
	}

	/// <summary>
	/// Signals that no more animation frames will be added.
	/// </summary>
	public void CloseFrames()
	{
		JxlEncoderNativeMethod.JxlEncoderCloseFrames(_encoderPtr);
	}

	/// <summary>
	/// Signals that no more metadata boxes will be added.
	/// </summary>
	public void CloseBoxes()
	{
		JxlEncoderNativeMethod.JxlEncoderCloseBoxes(_encoderPtr);
	}

	/// <summary>
	/// Signals that no more image data will be added.
	/// </summary>
	public void CloseInput()
	{
		JxlEncoderNativeMethod.JxlEncoderCloseInput(_encoderPtr);
	}

	/// <summary>
	/// Encodes the image and returns the compressed data as a byte array.
	/// </summary>
	/// <returns>A byte array containing the compressed JXL data.</returns>
	public byte[] Encode()
	{
		MemoryStream memoryStream = new MemoryStream();
		Encode(memoryStream);
		return memoryStream.ToArray();
	}

	/// <summary>
	/// Encodes the image and writes the compressed data to the specified stream.
	/// </summary>
	/// <param name="stream">The stream to write the compressed data to.</param>
	/// <exception cref="T:System.InvalidOperationException">Thrown if the encoder encounters an error during processing.</exception>
	public unsafe void Encode(Stream stream)
	{
		CloseInput();
		byte[] array = new byte[8192];
		while (true)
		{
			nuint avail_out = (nuint)array.Length;
			fixed (byte* ptr = array)
			{
				nint next_out = (nint)ptr;
				JxlEncoderStatus jxlEncoderStatus = JxlEncoderNativeMethod.JxlEncoderProcessOutput(_encoderPtr, ref next_out, ref avail_out);
				ReadOnlySpan<byte> buffer = new ReadOnlySpan<byte>(ptr, array.Length - (int)avail_out);
				if (buffer.Length > 0)
				{
					stream.Write(buffer);
				}
				switch (jxlEncoderStatus)
				{
				case JxlEncoderStatus.Success:
					return;
				case JxlEncoderStatus.Error:
					throw new InvalidOperationException("JxlEncoderProcessOutput failed with error status.");
				}
			}
		}
	}

	/// <summary>
	/// Sets a custom output processor for handling the compressed data.
	/// </summary>
	/// <param name="outputProcessor">The output processor to use.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the output processor.</exception>
	public void SetOutputProcessor(JxlEncoderOutputProcessor outputProcessor)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetOutputProcessor(_encoderPtr, in outputProcessor) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set output processor.");
		}
	}

	/// <summary>
	/// Flushes any buffered input data.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to flush the input.</exception>
	public void FlushInput()
	{
		if (JxlEncoderNativeMethod.JxlEncoderFlushInput(_encoderPtr) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to flush input.");
		}
	}

	/// <summary>
	/// Releases the unmanaged resources used by the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoder" /> and optionally releases the managed resources.
	/// </summary>
	/// <param name="disposing">true to release both managed and unmanaged resources; false to release only unmanaged resources.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if ((nint)_encoderPtr != IntPtr.Zero)
			{
				JxlEncoderNativeMethod.JxlEncoderDestroy(_encoderPtr);
				_encoderPtr = IntPtr.Zero;
			}
			if ((nint)_parallelRunnerPtr != IntPtr.Zero)
			{
				JxlParallelRunnerNativeMethod.JxlResizableParallelRunnerDestroy(_parallelRunnerPtr);
				_parallelRunnerPtr = IntPtr.Zero;
			}
			disposedValue = true;
		}
	}

	/// <summary>
	/// Finalizes an instance of the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoder" /> class.
	/// </summary>
	~JxlEncoder()
	{
		Dispose(disposing: false);
	}

	/// <summary>
	/// Releases all resources used by the <see cref="T:Starward.Codec.JpegXL.Encode.JxlEncoder" />.
	/// </summary>
	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
