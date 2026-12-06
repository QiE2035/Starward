using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.GameInstall;
using Starward.Linux.Hosting;
using Xunit;

namespace Starward.Tests.GameInstall;

public class GameInstallPlannerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sw-plan-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }


    private static GameId Hk4e => new("1Z8W5NHUQb", GameBiz.hk4e_cn);


    private static GamePackage Package(string major = "7.3.0", string? predownload = null, params (string Version, string? Required, long Size)[] patches)
    {
        return new GamePackage
        {
            GameId = Hk4e,
            Main = new GamePackageVersion
            {
                Major = new GamePackageResource
                {
                    Version = major,
                    GamePackages = [new GamePackageFile { Url = "https://example/major.zip", Size = 40L << 30, DecompressedSize = 70L << 30 }],
                },
                Patches = patches.Select(x => new GamePackageResource
                {
                    Version = x.Version,
                    GamePackages = [new GamePackageFile { Url = "https://example/patch.zip", Size = x.Size, DecompressedSize = x.Size * 2 }],
                }).ToList(),
            },
            PreDownload = predownload is null ? null : new GamePackageVersion
            {
                Major = new GamePackageResource { Version = predownload },
            },
        };
    }


    private static GameInstallPlanner Planner(GamePackage package)
        => new((_, _) => Task.FromResult(new List<GamePackage> { package }));


    private void WriteConfig(string version)
    {
        string dir = Path.Combine(_root, "hk4e_cn");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "config.ini"), $"[General]\r\nchannel=1\r\ncps=mihoyo\r\ngame_version={version}\r\nsub_channel=0\r\n");
    }


    [Fact]
    public async Task A_fresh_directory_plans_the_full_package()
    {
        GameInstallPlan plan = await Planner(Package()).GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.True(plan.IsFreshInstall);
        Assert.False(plan.IsUpToDate);
        Assert.False(plan.IsPatch);
        Assert.Equal("7.3.0", plan.TargetVersion);
        Assert.Equal(40L << 30, plan.DownloadBytes);
        Assert.Equal(70L << 30, plan.InstallBytes);
        Assert.Contains("完整包", plan.Describe());
    }


    [Fact]
    public async Task An_installed_old_version_prefers_a_matching_patch()
    {
        WriteConfig("7.2.0");
        File.WriteAllText(Path.Combine(_root, "hk4e_cn", "YuanShen.exe"), string.Empty);

        GameInstallPlan plan = await Planner(Package(patches: [("7.2.0-7.3.0", null, 3L << 30)]))
            .GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.False(plan.IsFreshInstall);
        Assert.True(plan.IsPatch);
        Assert.Equal(3L << 30, plan.DownloadBytes);
        Assert.Equal("7.2.0 → 7.3.0", plan.Describe().Split('：')[0]);
        Assert.Contains("增量补丁", plan.Describe());
    }


    [Fact]
    public async Task An_up_to_date_install_costs_nothing()
    {
        WriteConfig("7.3.0");

        GameInstallPlan plan = await Planner(Package()).GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.True(plan.IsUpToDate);
        Assert.Equal("已是最新 7.3.0", plan.Describe());
    }


    [Fact]
    public async Task Predownload_is_reported_even_when_up_to_date()
    {
        WriteConfig("7.3.0");

        GameInstallPlan plan = await Planner(Package(predownload: "7.4.0")).GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.True(plan.HasPredownload);
        Assert.Equal("7.4.0", plan.PredownloadVersion);
        Assert.Contains("可预下载 7.4.0", plan.Describe());
    }


    [Fact]
    public async Task A_patch_below_the_required_client_version_is_not_offered()
    {
        WriteConfig("6.0.0");

        GameInstallPlan plan = await Planner(Package(patches: [("7.2.0-7.3.0", "7.2.0", 3L << 30)]))
            .GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.False(plan.IsPatch);
        Assert.Equal(40L << 30, plan.DownloadBytes);
    }


    [Fact]
    public async Task A_channel_build_newer_than_the_official_package_is_not_called_an_update()
    {
        WriteConfig("7.2.0");

        GameInstallPlan plan = await Planner(Package(major: "5.5.0")).GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.True(plan.IsInstalledNewer);
        Assert.False(plan.IsUpToDate);
        Assert.Contains("渠道客户端", plan.Describe());
    }


    [Fact]
    public void Compare_orders_dotted_versions_numerically()
    {
        Assert.True(GameInstallPlan.Compare("7.2.0", "5.5.0") > 0);
        Assert.True(GameInstallPlan.Compare("5.5.0", "7.2.0") < 0);
        Assert.Equal(0, GameInstallPlan.Compare("7.2.0", "7.2"));
        Assert.True(GameInstallPlan.Compare("7.10.0", "7.9.0") > 0);
    }


    [Fact]
    public async Task A_missing_package_entry_is_reported()
    {
        var planner = new GameInstallPlanner((_, _) => Task.FromResult(new List<GamePackage>()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => planner.GetPlanAsync(Hk4e, _root));
    }


    [Fact]
    public void FindPatch_requires_a_version_overlap()
    {
        var version = new GamePackageVersion
        {
            Patches =
            [
                new GamePackageResource { Version = "7.1.0-7.3.0" },
            ],
        };

        Assert.NotNull(GameInstallPlanner.FindPatch(version, "7.1.0"));
        Assert.Null(GameInstallPlanner.FindPatch(version, "7.2.0"));
        Assert.Null(GameInstallPlanner.FindPatch(new GamePackageVersion { Patches = [] }, "7.1.0"));
    }


    [Fact]
    public void ReadInstalledVersion_reads_the_ini_and_tolerates_absence()
    {
        Assert.Null(GameInstallPlanner.ReadInstalledVersion(Path.Combine(_root, "nope")));

        WriteConfig("7.2.0");
        Assert.Equal("7.2.0", GameInstallPlanner.ReadInstalledVersion(Path.Combine(_root, "hk4e_cn")));
    }


    [Fact]
    public void FreeSpace_reads_the_filesystem_that_holds_the_path()
    {
        Assert.True(GameInstallPlanner.FreeSpace(_root) > 0);
        Assert.Equal(0, GameInstallPlanner.FreeSpace(string.Empty));
    }


    [Fact]
    public void Bytes_formats_each_magnitude()
    {
        Assert.Equal("40 GiB", GameInstallPlan.Bytes(40L << 30));
        Assert.Equal("1.5 MiB", GameInstallPlan.Bytes((long)(1.5 * (1 << 20))));
        Assert.Equal("512 B", GameInstallPlan.Bytes(512));
    }


    [Fact]
    public async Task The_live_api_describes_a_real_package()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_LIVE") != "1")
        {
            return;
        }

        var client = CoreClientFactory.CreateHoYoPlayClient();
        GameInstallPlan plan = await new GameInstallPlanner(client).GetPlanAsync(Hk4e, Path.Combine(_root, "hk4e_cn"));

        Assert.True(plan.DownloadBytes > 20L << 30, $"download bytes {plan.DownloadBytes}");
        Assert.True(plan.TargetVersion.Split('.').Length >= 3, plan.TargetVersion);
    }
}
