using System;

namespace Starward.Codec.AVIF;

[Flags]
public enum avifPlanesFlag : uint
{
	YUV = 1u,
	Alpha = 2u,
	ALL = 0xFFu
}
