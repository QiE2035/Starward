using System;

namespace Starward.Codec.UltraHdr;

public abstract class UhdrCodec
{
	protected nint _codecPtr;

	public static string Version => "1.4.0";

	public static string CommitHash => "5fa99b5271a3c80a13c78062d7adc6310222dd8e";

	/// <summary>
	/// check if it is a valid ultrahdr image.
	/// True if the input data has a primary image, gain map image and gain map metadata. False if any
	/// errors are encountered during parsing process or if the image does not have primary
	/// image or gainmap image or gainmap metadata
	/// </summary>
	/// <param name="bytes"></param>
	/// <returns></returns>
	public unsafe static bool IsUhdrImage(ReadOnlySpan<byte> bytes)
	{
		fixed (byte* data = bytes)
		{
			return UhdrNativeMethod.is_uhdr_image((nint)data, bytes.Length) != 0;
		}
	}

	/// <summary>
	/// Enable/Disable GPU acceleration.
	/// If enabled, certain operations (if possible) of uhdr encode/decode will be offloaded to GPU.
	/// NOTE: It is entirely possible for this API to have no effect on the encode/decode operation
	/// </summary>
	/// <param name="enable">enable/disbale gpu acceleration</param>
	public void EnableGpuAcceleration(bool enable)
	{
		UhdrNativeMethod.uhdr_enable_gpu_acceleration(_codecPtr, enable ? 1 : 0).ThrowIfError();
	}

	/// <summary>
	/// Add mirror effect.
	/// </summary>
	/// <param name="direction">MirrorVertical or MirrorHorizontal</param>
	public void AddEffectMirror(UhdrMirrorDirection direction)
	{
		UhdrNativeMethod.uhdr_add_effect_mirror(_codecPtr, direction).ThrowIfError();
	}

	/// <summary>
	/// Add rotate effect.<br />
	/// 90 - rotate clockwise by 90 degrees<br />
	/// 180 - rotate clockwise by 180 degrees<br />
	/// 270 - rotate clockwise by 270 degrees
	/// </summary>
	/// <param name="degrees">clockwise degrees</param>
	public void AddEffectRotate(int degrees)
	{
		UhdrNativeMethod.uhdr_add_effect_rotate(_codecPtr, degrees).ThrowIfError();
	}

	/// <summary>
	/// Add crop effect. Crop coordinate in pixels.
	/// </summary>
	/// <param name="left"></param>
	/// <param name="right"></param>
	/// <param name="top"></param>
	/// <param name="bottom"></param>
	public void AddEffectCrop(int left, int right, int top, int bottom)
	{
		UhdrNativeMethod.uhdr_add_effect_crop(_codecPtr, left, right, top, bottom).ThrowIfError();
	}

	/// <summary>
	/// Add resize effect.
	/// </summary>
	/// <param name="width"></param>
	/// <param name="height"></param>
	public void AddEffectResize(int width, int height)
	{
		UhdrNativeMethod.uhdr_add_effect_resize(_codecPtr, width, height).ThrowIfError();
	}
}
