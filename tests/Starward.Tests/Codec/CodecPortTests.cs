using Starward.Codec.AVIF;
using Xunit;

namespace Starward.Tests.Codec;

/// <summary>
/// Proves the Linux build of Starward.Codec binds the system codec libraries instead of the
/// Windows DLLs the nuget package ships.
/// </summary>
public class CodecPortTests
{
    [Fact]
    public void The_avif_wrapper_loads_the_system_libavif()
    {
        string version = avifNativeMethod.avifVersion().ToString();

        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.Matches(@"^\d+\.\d+", version);
    }

    [Fact]
    public void The_avif_wrapper_reports_the_decoders_it_bound_to()
    {
        string? codecs = avifNativeMethod.avifCodecVersions();

        Assert.False(string.IsNullOrWhiteSpace(codecs));
    }

    [Fact]
    public void The_ultrahdr_wrapper_reports_absence_rather_than_crashing_the_process()
    {
        // libultrahdr is not packaged on this distribution; the wrapper must surface a load
        // failure that the caller can turn into a capability downgrade.
        Assert.ThrowsAny<DllNotFoundException>(() => _ = new Starward.Codec.UltraHdr.UhdrEncoder());
    }
}
