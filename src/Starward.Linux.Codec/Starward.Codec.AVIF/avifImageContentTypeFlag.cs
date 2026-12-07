using System;

namespace Starward.Codec.AVIF;

/// <summary>
/// Types of image content that can be decoded.
/// </summary>
[Flags]
public enum avifImageContentTypeFlag : uint
{
	None = 0u,
	/// <summary>
	/// Color only or alpha only is not currently supported.
	/// </summary>
	ColorAndAlpha = 3u,
	GainMap = 4u,
	ALL = ColorAndAlpha | GainMap,
	DecodeDefault = 3u
}
