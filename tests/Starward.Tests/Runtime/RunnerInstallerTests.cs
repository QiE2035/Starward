using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Runtime;

public class RunnerInstallerTests
{
    [Fact]
    public void Skips_foreign_architecture_Proton_assets()
    {
        Assert.True(RunnerInstaller.IsCompatibleArchive("GE-Proton11-19-x86_64.tar.gz"));
        Assert.False(RunnerInstaller.IsCompatibleArchive("GE-Proton11-19-aarch64.tar.gz"));
        Assert.False(RunnerInstaller.IsCompatibleArchive("GE-Proton11-19-arm64.tar.gz"));
    }

    [Fact]
    public void Rejects_non_Proton_archives_and_checksum_files()
    {
        Assert.False(RunnerInstaller.IsCompatibleArchive("GE-Proton11-19-x86_64.sha512sum"));
        Assert.False(RunnerInstaller.IsCompatibleArchive("vkd3d-proton-3.2.tar.zst"));
    }
}
