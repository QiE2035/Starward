using System;
using System.IO;
using System.Linq;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.PlayTime;
using Xunit;

namespace Starward.Linux.Tests.PlayTime;

[Collection("database")]
public class PlayTimeServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-pt-" + Guid.NewGuid().ToString("N")[..8]);

    private static readonly GameBiz Genshin = new(GameBiz.hk4e_cn);

    public PlayTimeServiceTests()
    {
        Directory.CreateDirectory(_root);
        StarwardDatabase.SetDatabase(_root);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static DateTimeOffset At(int hour) => new(2026, 12, 7, hour, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void Session_shorter_than_the_threshold_is_ignored()
    {
        var service = new PlayTimeService();
        Assert.Null(service.Record(Genshin, 100, At(10), At(10).AddSeconds(5)));
        Assert.Empty(service.Totals());
    }

    [Fact]
    public void Session_is_recorded_once_and_rolls_up()
    {
        var service = new PlayTimeService();
        var recorded = service.Record(Genshin, 100, At(10), At(11).AddMinutes(30));

        Assert.NotNull(recorded);
        Assert.Equal(TimeSpan.FromMinutes(90), recorded!.Duration);

        var total = Assert.Single(service.Totals());
        Assert.Equal(Genshin.Value, total.Biz.Value);
        Assert.Equal(TimeSpan.FromMinutes(90), total.Total);
        Assert.Equal(1, total.Sessions);
    }

    [Fact]
    public void Recording_the_same_session_twice_does_not_double_count()
    {
        var service = new PlayTimeService();
        service.Record(Genshin, 100, At(10), At(11));
        service.Record(Genshin, 100, At(10), At(11));

        Assert.Equal(TimeSpan.FromMinutes(60), Assert.Single(service.Totals()).Total);
    }

    [Fact]
    public void Two_games_are_reported_separately()
    {
        var service = new PlayTimeService();
        service.Record(Genshin, 100, At(10), At(12));
        service.Record(new GameBiz(GameBiz.hkrpg_cn), 200, At(13), At(14));

        var totals = service.Totals();
        Assert.Equal(2, totals.Count);
        Assert.Equal(TimeSpan.FromHours(2), totals[0].Total);
        Assert.Equal(TimeSpan.FromHours(1), totals[1].Total);
    }

    [Fact]
    public void Daily_totals_cover_every_day_in_the_window()
    {
        var service = new PlayTimeService();
        service.Record(Genshin, 100, At(10), At(12));

        var daily = service.DailyTotals(Genshin, days: 7, now: At(18));

        Assert.Equal(7, daily.Count);
        Assert.Equal(TimeSpan.FromHours(2), daily[^1].Total);
        Assert.Equal(TimeSpan.Zero, daily[0].Total);
    }
}
