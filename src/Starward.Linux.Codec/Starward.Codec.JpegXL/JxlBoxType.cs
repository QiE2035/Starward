using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Starward.Codec.JpegXL;

/// <summary>
/// Data type holding the 4-character type name of an ISOBMFF box.
/// </summary>
[InlineArray(4)]
public struct JxlBoxType : IEquatable<JxlBoxType>, IEquatable<ReadOnlySpan<byte>>, IEquatable<string>
{
	private byte _element0;

	/// <summary>
	/// EXIF metadata box type ("Exif").
	/// </summary>
	public static JxlBoxType Exif => new JxlBoxType("Exif"u8);

	/// <summary>
	/// XMP metadata box type ("xml ").
	/// </summary>
	public static JxlBoxType XMP => new JxlBoxType("xml "u8);

	/// <summary>
	/// JUMBF metadata box type ("jumb ").
	/// </summary>
	public static JxlBoxType JUMBF => new JxlBoxType("jumb "u8);

	/// <summary>
	/// HDR-GM metadata box type ("jhgm ").
	/// </summary>
	public static JxlBoxType HDRGainMap => new JxlBoxType("jhgm "u8);

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.JxlBoxType" /> struct from a span of bytes.
	/// </summary>
	/// <param name="value">The span of bytes representing the box type. Must be 4 bytes or less.</param>
	/// <exception cref="T:System.ArgumentOutOfRangeException">Thrown when the value is more than 4 bytes.</exception>
	public JxlBoxType(ReadOnlySpan<byte> value)
	{
		this = default;
		if (value.Length > 4)
		{
			throw new ArgumentOutOfRangeException("value", "Box type byte span must be at most 4 bytes.");
		}
		value.CopyTo(MemoryMarshal.CreateSpan(ref _element0, 4));
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="T:Starward.Codec.JpegXL.JxlBoxType" /> struct from a string.
	/// </summary>
	/// <param name="value">The string representing the box type. Must be 4 characters or less.</param>
	/// <exception cref="T:System.ArgumentOutOfRangeException">Thrown when the value is more than 4 characters.</exception>
	public JxlBoxType(string value)
	{
		this = default;
		if (value.Length > 4)
		{
			throw new ArgumentOutOfRangeException("value", "Box type string must be at most 4 characters.");
		}
		Encoding.UTF8.GetBytes(value, MemoryMarshal.CreateSpan(ref _element0, 4));
	}

	/// <summary>
	/// Box type as a string.
	/// </summary>
	/// <returns></returns>
	public override string ToString()
	{
		return Encoding.UTF8.GetString(AsSpan());
	}

	/// <summary>
	/// Indicates whether the current object is equal to another object of the same type.
	/// </summary>
	/// <param name="other">An object to compare with this object.</param>
	/// <returns><see langword="true" /> if the current object is equal to the other parameter; otherwise, <see langword="false" />.</returns>
	public bool Equals(JxlBoxType other)
	{
		return AsSpan().SequenceEqual(other.AsSpan());
	}

	/// <summary>
	/// Gets a read-only span representing the box type.
	/// </summary>
	/// <returns>A read-only span of bytes.</returns>
	public ReadOnlySpan<byte> AsSpan()
	{
		return MemoryMarshal.CreateReadOnlySpan(in _element0, 4);
	}

	/// <summary>
	/// Indicates whether the current object is equal to a span of bytes.
	/// </summary>
	/// <param name="other">A span of bytes to compare with this object.</param>
	/// <returns><see langword="true" /> if the current object is equal to the other parameter; otherwise, <see langword="false" />.</returns>
	public bool Equals(ReadOnlySpan<byte> other)
	{
		return AsSpan().SequenceEqual(other);
	}

	/// <summary>
	/// Indicates whether the current object is equal to a string.
	/// </summary>
	/// <param name="other">A string to compare with this object.</param>
	/// <returns><see langword="true" /> if the current object is equal to the other parameter; otherwise, <see langword="false" />.</returns>
	public bool Equals(string? other)
	{
		if (string.IsNullOrWhiteSpace(other) || other.Length > 4)
		{
			return false;
		}
		Span<byte> span = stackalloc byte[4];
		Encoding.UTF8.GetBytes(other, span);
		return AsSpan().SequenceEqual(span);
	}

	public override bool Equals([NotNullWhen(true)] object? obj)
	{
		if (obj is JxlBoxType other)
		{
			return Equals(other);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return ToString().GetHashCode();
	}

	public static bool operator ==(JxlBoxType left, JxlBoxType right)
	{
		return left.Equals(right);
	}

	public static bool operator !=(JxlBoxType left, JxlBoxType right)
	{
		return !left.Equals(right);
	}
}
