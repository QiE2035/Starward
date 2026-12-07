using System;

namespace Starward.Codec.AVIF;

/// <summary>
/// Optional transformation structs
/// </summary>
[Flags]
public enum avifTransformFlag : uint
{
	NONE = 0u,
	PASP = 1u,
	CLAP = 2u,
	IROT = 4u,
	IMIR = 8u
}
