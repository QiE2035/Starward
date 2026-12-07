using System.IO;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.GameInstall;
using Xunit;

namespace Starward.Tests.GameInstall;

public class UninstallTests
{
    private static readonly GameId Hk4e = new() { Id = "1Z8W5NHUQb", GameBiz = GameBiz.hk4e_cn };


    [Fact]
    public async Task Uninstall_removes_the_folder_and_its_files()
    {
        string root = Directory.CreateTempSubdirectory("sw-uninstall-").FullName;
        string game = Path.Combine(root, "hk4e_cn");
        Directory.CreateDirectory(Path.Combine(game, "YuanShen_Data", "Plugins"));
        await File.WriteAllTextAsync(Path.Combine(game, "YuanShen.exe"), "exe");
        await File.WriteAllTextAsync(Path.Combine(game, "YuanShen_Data", "Plugins", "PCGameSDK.dll"), "dll");

        using var service = new InstallService();
        UninstallResult result = await service.UninstallAsync(Hk4e, game);

        Assert.True(result.Success, result.Error);
        Assert.False(Directory.Exists(game));
        Assert.True(Directory.Exists(root));
        Directory.Delete(root, true);
    }


    [Fact]
    public async Task Uninstall_keeps_screenshots_when_a_backup_folder_is_given()
    {
        string root = Directory.CreateTempSubdirectory("sw-uninstall-").FullName;
        string game = Path.Combine(root, "hk4e_cn");
        string shots = Path.Combine(game, "ScreenShot");
        string backup = Path.Combine(root, "shots");
        Directory.CreateDirectory(shots);
        await File.WriteAllTextAsync(Path.Combine(shots, "2026-12-07.png"), "png");

        using var service = new InstallService();
        UninstallResult result = await service.UninstallAsync(Hk4e, game, shots, backup);

        Assert.True(result.Success, result.Error);
        Assert.True(File.Exists(Path.Combine(backup, "2026-12-07.png")));
        Directory.Delete(root, true);
    }


    [Fact]
    public async Task Uninstall_of_a_missing_folder_reports_failure_instead_of_throwing()
    {
        using var service = new InstallService();
        UninstallResult result = await service.UninstallAsync(Hk4e, Path.Combine(Path.GetTempPath(), "sw-does-not-exist-" + System.Guid.NewGuid().ToString("N")));

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }
}
