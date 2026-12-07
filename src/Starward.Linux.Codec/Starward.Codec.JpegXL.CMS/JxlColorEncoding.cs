using System;
using System.Diagnostics.CodeAnalysis;

namespace Starward.Codec.JpegXL.CMS;

/// <summary>
/// Color encoding of the image as structured information.
/// </summary>
public struct JxlColorEncoding : IEquatable<JxlColorEncoding>
{
	/// <summary>
	/// Color space of the image data.
	/// </summary>
	public JxlColorSpace ColorSpace;

	/// <summary>
	/// Built-in white point. If this value is <see cref="F:Starward.Codec.JpegXL.CMS.JxlWhitePoint.Custom" />, must
	/// use the numerical white point values from <see cref="F:Starward.Codec.JpegXL.CMS.JxlColorEncoding.WhitePointXY" />.
	/// </summary>
	public JxlWhitePoint WhitePoint;

	/// <summary>
	/// Numerical whitepoint values in CIE xy space.
	/// </summary>
	public JxlPoint WhitePointXY;

	/// <summary>
	/// Built-in RGB primaries. If this value is <see cref="F:Starward.Codec.JpegXL.CMS.JxlPrimaries.Custom" />, must
	/// use the numerical primaries values below. This field and the custom values
	/// below are unused and must be ignored if the color space is
	/// <see cref="F:Starward.Codec.JpegXL.CMS.JxlColorSpace.Gray" /> or <see cref="F:Starward.Codec.JpegXL.CMS.JxlColorSpace.XYB" />.
	/// </summary>
	public JxlPrimaries Primaries;

	/// <summary>
	/// Numerical red primary values in CIE xy space.
	/// </summary>
	public JxlPoint PrimariesRedXY;

	/// <summary>
	/// Numerical green primary values in CIE xy space.
	/// </summary>
	public JxlPoint PrimariesGreenXY;

	/// <summary>
	/// Numerical blue primary values in CIE xy space.
	/// </summary>
	public JxlPoint PrimariesBlueXY;

	/// <summary>
	/// Transfer function if <c>have_gamma</c> is 0
	/// </summary>
	public JxlTransferFunction TransferFunction;

	/// <summary>
	/// Gamma value used when <see cref="F:Starward.Codec.JpegXL.CMS.JxlColorEncoding.TransferFunction" /> is <see cref="F:Starward.Codec.JpegXL.CMS.JxlTransferFunction.Gamma" />
	/// </summary>
	public double Gamma;

	/// <summary>
	/// Rendering intent defined for the color profile.
	/// </summary>
	public JxlRenderingIntent RenderingIntent;

	/// <summary>
	/// sRGB color encoding
	/// </summary>
	public static JxlColorEncoding SRGB => new JxlColorEncoding
	{
		ColorSpace = JxlColorSpace.RGB,
		Primaries = JxlPrimaries.sRGB,
		WhitePoint = JxlWhitePoint.D65,
		TransferFunction = JxlTransferFunction.sRGB
	};

	/// <summary>
	/// Linear sRGB color encoding
	/// </summary>
	public static JxlColorEncoding LinearSRGB => new JxlColorEncoding
	{
		ColorSpace = JxlColorSpace.RGB,
		WhitePoint = JxlWhitePoint.D65,
		Primaries = JxlPrimaries.sRGB,
		TransferFunction = JxlTransferFunction.Linear
	};

	/// <summary>
	/// Display P3 color encoding
	/// </summary>
	public static JxlColorEncoding DisplayP3 => new JxlColorEncoding
	{
		ColorSpace = JxlColorSpace.RGB,
		WhitePoint = JxlWhitePoint.D65,
		Primaries = JxlPrimaries.P3,
		TransferFunction = JxlTransferFunction.sRGB
	};

	/// <summary>
	/// HDR10 color encoding
	/// </summary>
	public static JxlColorEncoding HDR10 => new JxlColorEncoding
	{
		ColorSpace = JxlColorSpace.RGB,
		WhitePoint = JxlWhitePoint.D65,
		Primaries = JxlPrimaries.BT2100,
		TransferFunction = JxlTransferFunction.PQ
	};

	public bool Equals(JxlColorEncoding other)
	{
		if (ColorSpace != other.ColorSpace)
		{
			return false;
		}
		if (WhitePoint != JxlWhitePoint.Custom && other.WhitePoint != JxlWhitePoint.Custom && WhitePoint != other.WhitePoint)
		{
			return false;
		}
		if (Primaries != JxlPrimaries.Custom && other.Primaries != JxlPrimaries.Custom && Primaries != other.Primaries)
		{
			return false;
		}
		if (TransferFunction != JxlTransferFunction.Gamma && other.TransferFunction != JxlTransferFunction.Gamma && TransferFunction != other.TransferFunction)
		{
			return false;
		}
		if (ColorSpace == other.ColorSpace && WhitePoint == other.WhitePoint && Primaries == other.Primaries && TransferFunction == other.TransferFunction)
		{
			return true;
		}
		if (WhitePointXY.Equals(other.WhitePointXY) && PrimariesRedXY.Equals(other.PrimariesRedXY) && PrimariesGreenXY.Equals(other.PrimariesGreenXY) && PrimariesBlueXY.Equals(other.PrimariesBlueXY) && Gamma.Equals(other.Gamma))
		{
			return RenderingIntent == other.RenderingIntent;
		}
		return false;
	}

	public override bool Equals([NotNullWhen(true)] object? obj)
	{
		if (obj is JxlColorEncoding other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return base.GetHashCode();
	}

	public static bool operator ==(JxlColorEncoding left, JxlColorEncoding right)
	{
		return left.Equals(right);
	}

	public static bool operator !=(JxlColorEncoding left, JxlColorEncoding right)
	{
		return !(left == right);
	}
}
