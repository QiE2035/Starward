using System;

namespace Starward.Codec.ICC;

internal readonly struct cmsBool(bool value) : IEquatable<cmsBool>
{
	public static readonly cmsBool True = true;

	public static readonly cmsBool False = false;

	public readonly int Value = (value ? 1 : 0);

	public bool Equals(cmsBool other)
	{
		return (bool)this == (bool)other;
	}

	public static implicit operator cmsBool(bool value)
	{
		return new cmsBool(value);
	}

	public static implicit operator bool(cmsBool value)
	{
		return value.Value != 0;
	}
}
