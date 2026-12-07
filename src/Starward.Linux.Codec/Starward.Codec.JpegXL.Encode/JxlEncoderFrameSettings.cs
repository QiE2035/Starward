using System;
using Starward.Codec.JpegXL.CodeStream;

namespace Starward.Codec.JpegXL.Encode;

/// <summary>
/// A class that holds the settings for a single frame when encoding a Jpeg XL image.
/// </summary>
public class JxlEncoderFrameSettings
{
	private JxlEncoderFrameSettingsPtr _frameSettingsPtr;

	/// <summary>
	/// Gets or sets a value indicating whether to use lossless encoding for this frame.
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the value.</exception>
	public bool Lossless
	{
		get;
		set
		{
			if (JxlEncoderNativeMethod.JxlEncoderSetFrameLossless(_frameSettingsPtr, value) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set Lossless.");
			}
			field = value;
		}
	}

	/// <summary>
	/// Gets or sets the Butteraugli distance for this frame.
	/// <para>A lower distance means higher quality. 0.0 is lossless, 1.0 is a visually lossless sweet spot, and higher values are lower quality.</para>
	/// <para>The value is clamped between 0.0 and 25.0.</para>
	/// <para>Default is 1.0.</para>
	/// </summary>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the value.</exception>
	public float Distance
	{
		get;
		set
		{
			value = Math.Clamp(value, 0f, 25f);
			if (JxlEncoderNativeMethod.JxlEncoderSetFrameDistance(_frameSettingsPtr, value) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set Distance.");
			}
			field = value;
		}
	} = 1f;

	/// <summary>
	/// Gets or sets the quality of the frame, where 100 is lossless and 0 is the lowest quality.
	/// <para>This is an alternative to setting the <see cref="P:Starward.Codec.JpegXL.Encode.JxlEncoderFrameSettings.Distance" /> directly.</para>
	/// </summary>
	public float Quality
	{
		get
		{
			return DistanceToQuality(Distance);
		}
		set
		{
			Distance = QualityToDistance(value);
		}
	}

	internal JxlEncoderFrameSettingsPtr GetPtr()
	{
		return _frameSettingsPtr;
	}

	internal JxlEncoderFrameSettings(JxlEncoderFrameSettingsPtr frameSettingsPtr)
	{
		_frameSettingsPtr = frameSettingsPtr;
		if ((nint)_frameSettingsPtr == IntPtr.Zero)
		{
			throw new JxlEncodeException("Failed to create JxlEncoderFrame.");
		}
	}

	/// <summary>
	/// Sets a specific encoder option for this frame.
	/// </summary>
	/// <param name="settingId">The ID of the setting to change.</param>
	/// <param name="value">The integer value to set.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the option.</exception>
	public void SetOption(JxlEncoderFrameSettingId settingId, long value)
	{
		if (JxlEncoderNativeMethod.JxlEncoderFrameSettingsSetOption(_frameSettingsPtr, settingId, value) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException($"Failed to set frame setting option: {settingId}");
		}
	}

	/// <summary>
	/// Sets a specific floating-point encoder option for this frame.
	/// </summary>
	/// <param name="settingId">The ID of the setting to change.</param>
	/// <param name="value">The float value to set.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the option.</exception>
	public void SetFloatOption(JxlEncoderFrameSettingId settingId, float value)
	{
		if (JxlEncoderNativeMethod.JxlEncoderFrameSettingsSetFloatOption(_frameSettingsPtr, settingId, value) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException($"Failed to set frame setting float option: {settingId}");
		}
	}

	/// <summary>
	/// Overrides the frame header information for this frame.
	/// </summary>
	/// <param name="frameHeader">The frame header to set.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the header.</exception>
	public void SetFrameHeader(in JxlFrameHeader frameHeader)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetFrameHeader(_frameSettingsPtr, in frameHeader) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set frame header.");
		}
	}

	/// <summary>
	/// Sets the name of this frame.
	/// </summary>
	/// <param name="name">The name to set.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the name.</exception>
	public void SetFrameName(string name)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetFrameName(_frameSettingsPtr, name) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set frame name.");
		}
	}

	/// <summary>
	/// Sets the bit depth for this frame.
	/// </summary>
	/// <param name="bitDepth">The bit depth information.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the bit depth.</exception>
	public void SetFrameBitDepth(in JxlBitDepth bitDepth)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetFrameBitDepth(_frameSettingsPtr, in bitDepth) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set frame bit depth.");
		}
	}

	/// <summary>
	/// Sets the blend information for an extra channel.
	/// </summary>
	/// <param name="index">The index of the extra channel.</param>
	/// <param name="blendInfo">The blend information.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the blend info.</exception>
	public void SetExtraChannelBlendInfo(nuint index, in JxlBlendInfo blendInfo)
	{
		if (JxlEncoderNativeMethod.JxlEncoderSetExtraChannelBlendInfo(_frameSettingsPtr, index, in blendInfo) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to set extra channel blend info.");
		}
	}

	/// <summary>
	/// Adds an image frame to the encoder with the specified pixel format and buffer.
	/// </summary>
	/// <param name="pixelFormat">The pixel format of the input buffer.</param>
	/// <param name="buffer">A span containing the raw pixel data.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to add the frame.</exception>
	public unsafe void AddImageFrame(in JxlPixelFormat pixelFormat, ReadOnlySpan<byte> buffer)
	{
		fixed (byte* buffer2 = buffer)
		{
			if (JxlEncoderNativeMethod.JxlEncoderAddImageFrame(_frameSettingsPtr, in pixelFormat, (nint)buffer2, (nuint)buffer.Length) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to add image frame.");
			}
		}
	}

	/// <summary>
	/// Adds a JPEG frame to the encoder for recompression.
	/// </summary>
	/// <param name="buffer">A span containing the raw JPEG data.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to add the frame.</exception>
	public unsafe void AddJpegFrame(ReadOnlySpan<byte> buffer)
	{
		fixed (byte* buffer2 = buffer)
		{
			if (JxlEncoderNativeMethod.JxlEncoderAddJPEGFrame(_frameSettingsPtr, (nint)buffer2, (nuint)buffer.Length) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to add JPEG frame.");
			}
		}
	}

	/// <summary>
	/// Adds a frame using a chunked input source, for streaming scenarios.
	/// </summary>
	/// <param name="isLastFrame">Whether this is the last frame of the image.</param>
	/// <param name="chunkedInputSource">The chunked input source providing the data.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to add the frame.</exception>
	public void AddChunkedFrame(bool isLastFrame, JxlChunkedFrameInputSource chunkedInputSource)
	{
		if (JxlEncoderNativeMethod.JxlEncoderAddChunkedFrame(_frameSettingsPtr, isLastFrame, in chunkedInputSource) != JxlEncoderStatus.Success)
		{
			throw new JxlEncodeException("Failed to add chunked frame.");
		}
	}

	/// <summary>
	/// Sets the buffer for an extra channel.
	/// </summary>
	/// <param name="index">The index of the extra channel.</param>
	/// <param name="pixelFormat">The pixel format of the input buffer.</param>
	/// <param name="buffer">A span containing the raw pixel data for the extra channel.</param>
	/// <exception cref="T:Starward.Codec.JpegXL.Encode.JxlEncodeException">Thrown if the native encoder fails to set the buffer.</exception>
	public unsafe void SetExtraChannelBuffer(uint index, in JxlPixelFormat pixelFormat, ReadOnlySpan<byte> buffer)
	{
		fixed (byte* buffer2 = buffer)
		{
			if (JxlEncoderNativeMethod.JxlEncoderSetExtraChannelBuffer(_frameSettingsPtr, in pixelFormat, (nint)buffer2, (nuint)buffer.Length, index) != JxlEncoderStatus.Success)
			{
				throw new JxlEncodeException("Failed to set extra channel buffer.");
			}
		}
	}

	private static float QualityToDistance(float quality)
	{
		double num;
		if (quality >= 100f)
		{
			num = 0.0;
		}
		else if (quality >= 30f)
		{
			num = 0.1 + 0.09 * (double)(100f - quality);
		}
		else
		{
			num = ((!(quality >= 0f)) ? 25.0 : (0.017666666666666667 * (double)quality * (double)quality - 1.15 * (double)quality + 25.0));
		}
		return (float)num;
	}

	private static float DistanceToQuality(float distance)
	{
		double num;
		if (distance <= 0f)
		{
			num = 100.0;
		}
		else if (distance < 6.4f)
		{
			num = (910.0 - 100.0 * (double)distance) / 9.0;
		}
		else
		{
			num = ((!(distance < 25f)) ? 0.0 : (32.54716981132076 - 1.4150943396226414 * Math.Sqrt((double)(424f * distance - 2665f) / 15.0)));
		}
		return (float)num;
	}
}
