using System;
using System.IO;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.GameInstall;
using Xunit;

namespace Starward.Tests.GameInstall;

/// <summary>
/// The install stack is the upstream <c>Starward.GameInstall</c> library hosted through a small container; these
/// tests check the host wiring and, behind the live gate, that the pipeline really talks to the launcher API.
/// </summary>
public class InstallServiceTests
{
    private static readonly GameId Hk4e = new() { Id = "1Z8W5NHUQb", GameBiz = GameBiz.hk4e_cn };


    [Fact]
    public void The_container_resolves_the_pipeline()
    {
        using var service = new InstallService();

        Assert.Empty(service.All());
        Assert.Null(service.Find(Hk4e));
    }


    [Fact]
    public async Task The_live_pipeline_starts_a_task_and_reports_a_sized_plan()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_LIVE") != "1")
        {
            return;
        }

        using var service = new InstallService();
        string target = Path.Combine(Path.GetTempPath(), "sw-install-" + Guid.NewGuid().ToString("N"));

        InstallSnapshot prepared = await service.PrepareAsync(Hk4e, target);
        Assert.Equal("hk4e_cn", prepared.GameBiz);
        Assert.Equal(Path.GetFullPath(target), prepared.InstallPath);
        Assert.Null(prepared.Error);

        await service.StartAsync(Hk4e, target);

        // The pipeline fills the byte totals once its package step has run, which takes a moment.
        var deadline = DateTime.UtcNow.AddSeconds(90);
        InstallSnapshot? snapshot = null;
        while (DateTime.UtcNow < deadline)
        {
            snapshot = service.Find(Hk4e);
            if (snapshot is null || snapshot.Error is { Length: > 0 })
            {
                break;
            }

            if (snapshot.NetworkTotal > 0 || !snapshot.IsRunning)
            {
                break;
            }

            await Task.Delay(500);
        }

        Assert.NotNull(snapshot);
        Assert.Null(snapshot.Error);
        Assert.True(snapshot.NetworkTotal > 0, $"the plan reported {snapshot.NetworkTotal} bytes to fetch; last snapshot: {snapshot}");

        service.Stop(Hk4e, target);
        try
        {
            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }
        }
        catch (IOException)
        {
            // Logs are still being flushed; the temp directory is disposable either way.
        }
    }
}
