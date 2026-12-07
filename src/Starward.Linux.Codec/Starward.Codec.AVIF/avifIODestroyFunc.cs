namespace Starward.Codec.AVIF;

/// <summary>
/// Destroy must completely destroy all child structures *and* free the avifIO object itself.
/// This function pointer is optional, however, if the avifIO object isn't intended to be owned by
/// a libavif encoder/decoder.
/// </summary>
/// <param name="io"></param>
public unsafe delegate void avifIODestroyFunc(avifIO* io);
