// VP9Decoder: the JXR-free stand-in for the Media Foundation VP9/Vorbis decoder registrations.
//
// Responsible for: keeping upstream's VP9Helper compiling on Linux. The real decoder registers
//                  Media Foundation transforms, which only exist on Windows; every entry point here
//                  reports E_NOTIMPL so callers fall back instead of believing the codec loaded.
// Not responsible for: decoding VP9. Video thumbnails and the VP9 background path stay unavailable
//                      until a libvpx-backed decoder is written.
// Update when: a libvpx/Skia-backed decoder replaces the Media Foundation path.

namespace Starward.Codec.VP9Decoder;

public static class VP9Decoder
{
    private const int E_NOTIMPL = unchecked((int)0x80004001);

    public static int RegisterVP9DecoderLocal() => E_NOTIMPL;

    public static int UnregisterVP9DecoderLocal() => E_NOTIMPL;

    public static int RegisterVorbisDecoderLocal() => E_NOTIMPL;

    public static int UnregisterVorbisDecoderLocal() => E_NOTIMPL;
}
