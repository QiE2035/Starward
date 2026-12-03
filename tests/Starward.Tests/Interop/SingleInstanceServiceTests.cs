using Xunit;
using Starward.Linux.Interop;

namespace Starward.Tests.Interop;

public class SingleInstanceServiceTests
{
    private static string NewSocketPath() => Path.Combine(Path.GetTempPath(), $"sw-{Guid.NewGuid():N}.sock");

    [Fact]
    public void SecondInstanceForwardsArguments()
    {
        string path = NewSocketPath();
        using var first = new SingleInstanceService("starward-test", path);
        var received = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        first.SecondInstance += args => received.TrySetResult(args);

        Assert.True(first.TryStart([]));

        using var second = new SingleInstanceService("starward-test", path);
        Assert.False(second.TryStart(["show", "--page=setting"]));

        Assert.True(received.Task.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(["show", "--page=setting"], received.Task.Result);
    }

    [Fact]
    public void DisposedInstanceReleasesSocket()
    {
        string path = NewSocketPath();
        var first = new SingleInstanceService("starward-test", path);
        Assert.True(first.TryStart([]));
        first.Dispose();

        Assert.False(File.Exists(path));
        using var second = new SingleInstanceService("starward-test", path);
        Assert.True(second.TryStart([]));
    }

    [Fact]
    public void StaleSocketFileIsReplaced()
    {
        string path = NewSocketPath();
        File.WriteAllText(path, "stale");

        using var instance = new SingleInstanceService("starward-test", path);
        Assert.True(instance.TryStart([]));
    }
}
