using Starward.Linux.Data;
using Starward.Linux.Settings;
using Xunit;

namespace Starward.Tests.Settings;

[Collection("database")]
public sealed class AppSettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "starward-settings-" + Guid.NewGuid().ToString("N"))).FullName;

    public AppSettingsTests()
    {
        StarwardDatabase.SetDatabase(_folder);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try { Directory.Delete(_folder, true); } catch { }
    }

    [Fact]
    public void Settings_start_at_their_defaults()
    {
        var settings = new AppSettings();

        Assert.Equal(4, settings.PlayTimeDayStartHour);
        Assert.Equal(CloseWindowOption.Exit, settings.CloseWindow);
        Assert.Null(settings.ScreenshotFolder);
        Assert.Null(settings.DefaultRuntimeId);
        Assert.False(settings.EnableMangoHud);
        Assert.False(settings.EnableProtonLog);
    }

    [Fact]
    public void Values_survive_a_new_instance()
    {
        new AppSettings
        {
            PlayTimeDayStartHour = 5,
            CloseWindow = CloseWindowOption.MinimizeToTray,
            ScreenshotFolder = "  /home/player/图片/Starward  ",
            DefaultRuntimeId = "  dwproton  ",
            EnableMangoHud = true,
            EnableProtonLog = true,
        };

        var reread = new AppSettings();

        Assert.Equal(5, reread.PlayTimeDayStartHour);
        Assert.Equal(CloseWindowOption.MinimizeToTray, reread.CloseWindow);
        Assert.Equal("/home/player/图片/Starward", reread.ScreenshotFolder);
        Assert.Equal("dwproton", reread.DefaultRuntimeId);
        Assert.True(reread.EnableMangoHud);
        Assert.True(reread.EnableProtonLog);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(-1)]
    [InlineData(100)]
    public void Out_of_range_day_start_is_rejected_instead_of_stored(int hour)
    {
        var settings = new AppSettings();

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.PlayTimeDayStartHour = hour);
        Assert.Equal(4, settings.PlayTimeDayStartHour);
    }

    [Fact]
    public void A_bogus_stored_day_start_falls_back_to_the_calendar()
    {
        // A value written by an older build (or hand-edited) must not shift every chart by itself.
        StarwardDatabase.SetValue("Settings.PlayTimeDayStartHour", 99);

        Assert.Equal(4, new AppSettings().PlayTimeDayStartHour);
    }

    [Fact]
    public void An_unknown_close_option_reads_as_exit()
    {
        StarwardDatabase.SetValue("Settings.CloseWindowOption", 7);

        Assert.Equal(CloseWindowOption.Exit, new AppSettings().CloseWindow);
    }

    [Fact]
    public void A_blank_screenshot_folder_means_the_default()
    {
        var settings = new AppSettings { ScreenshotFolder = "   " };

        Assert.Null(settings.ScreenshotFolder);
    }
}
