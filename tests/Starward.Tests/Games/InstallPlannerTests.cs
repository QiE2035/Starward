using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Games;
using Xunit;

using GamePackages = Starward.Core.HoYoPlay.GamePackage;

namespace Starward.Tests.Games;

public sealed class InstallPlannerTests
{
    private static GamePackageFile File(string name, long size, long decompressed, string? language = null)
        => new() { Url = $"https://example.invalid/{name}", MD5 = "0123456789abcdef0123456789abcdef", Size = size, DecompressedSize = decompressed, Language = language };

    private static GamePackages Package(bool withMajor = true)
    {
        var resource = new GamePackageResource
        {
            Version = "5.5.0",
            GamePackages =
            [
                File("game.zip.001", 10L << 30, 20L << 30),
                File("game.zip.002", 4L << 30, 8L << 30),
            ],
            AudioPackages =
            [
                File("audio-zh.zip", 15L << 30, 30L << 30, "zh-cn"),
                File("audio-ja.zip", 19L << 30, 38L << 30, "ja-jp"),
            ],
        };

        return new GamePackages
        {
            GameId = GameId.FromGameBiz(new GameBiz(GameBiz.hk4e_cn))!,
            Main = new GamePackageVersion { Major = withMajor ? resource : null, Patches = [] },
        };
    }

    [Fact]
    public void Voice_packs_stay_out_unless_asked_for()
    {
        var plan = InstallPlanner.Build(Package(), new GameBiz(GameBiz.hk4e_cn));

        Assert.Equal(2, plan.Archives.Count);
        Assert.Equal(0, plan.AudioArchiveCount);
        Assert.Equal(14L << 30, plan.DownloadBytes);
        // Disk use is the decompressed figure, which is what the zips expand to.
        Assert.Equal(28L << 30, plan.RequiredBytes);
    }

    [Fact]
    public void Audio_archives_carry_their_language_and_add_to_both_totals()
    {
        var plan = InstallPlanner.Build(Package(), new GameBiz(GameBiz.hk4e_cn), includeAudio: true);

        Assert.Equal(4, plan.Archives.Count);
        Assert.Equal(2, plan.AudioArchiveCount);
        Assert.Contains(plan.Archives, x => x.IsAudio && x.Language == "ja-jp");
        Assert.Equal((14L + 34L) << 30, plan.DownloadBytes);
        Assert.Equal((28L + 68L) << 30, plan.RequiredBytes);
    }

    [Fact]
    public void A_package_without_a_full_archive_says_so_instead_of_planning_nothing()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => InstallPlanner.Build(Package(withMajor: false), new GameBiz(GameBiz.hk4e_cn)));

        Assert.Contains("Major", error.Message);
    }

    [Fact]
    public void Free_space_is_measured_on_the_parent_that_exists()
    {
        string missing = Path.Combine(Path.GetTempPath(), "starward-plan-" + Guid.NewGuid().ToString("N"), "Games", "hk4e_cn");

        long free = InstallPlanner.FreeBytes(missing);

        Assert.True(free > 0, $"free={free}");
    }

    [Fact]
    public void A_plan_that_cannot_fit_is_reported_as_such()
    {
        var plan = InstallPlanner.Build(Package(), new GameBiz(GameBiz.hk4e_cn));
        string root = Path.GetPathRoot(Path.GetTempPath())!;

        Assert.True(InstallPlanner.HasRoom(plan, root, reserveBytes: 0));
        Assert.False(InstallPlanner.HasRoom(plan, root, reserveBytes: long.MaxValue / 2));
    }
}
