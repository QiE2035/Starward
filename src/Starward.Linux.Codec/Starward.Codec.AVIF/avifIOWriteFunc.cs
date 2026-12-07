namespace Starward.Codec.AVIF;

public unsafe delegate avifResult avifIOWriteFunc(avifIO* io, uint writeFlags, ulong offset, nint data, nuint size);
