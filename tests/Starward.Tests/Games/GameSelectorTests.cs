using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Games;
using Xunit;

namespace Starward.Linux.Tests.Games;

[Collection("database")]
public class GameSelectorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-sel-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _games;
    private readonly string _outside;

    public GameSelectorTests()
    {
        _games = Path.Combine(_root, "Games");
        _outside = Path.Combine(_root, "elsewhere", "genshin-copy");
        Directory.CreateDirectory(_games);
        Directory.CreateDirectory(_outside);
        StarwardDatabase.SetDatabase(Directory.CreateDirectory(Path.Combine(_root, "db")).FullName);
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

    private string FakeGame(string directory, string executable = "YuanShen.exe")
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, executable), "");
        return directory;
    }

    private GameSelector NewSelector() => new(new InstallLocator([_games]));

    [Fact]
    public void Scanned_games_are_listed()
    {
        FakeGame(Path.Combine(_games, "hk4e_cn"));

        var all = NewSelector().All();

        var item = Assert.Single(all);
        Assert.False(item.IsManual);
        Assert.Equal(GameBiz.hk4e_cn, item.Installation.Game!.GameId);
    }

    [Fact]
    public void Manual_folder_outside_the_roots_is_listed_as_manual()
    {
        FakeGame(_outside);
        var selector = NewSelector();

        Assert.True(selector.Add(_outside));

        var item = Assert.Single(selector.All());
        Assert.True(item.IsManual);
    }

    [Fact]
    public void Manual_folder_missing_right_now_is_remembered()
    {
        var path = FakeGame(_outside);
        var selector = NewSelector();
        selector.Add(path);
        Directory.Delete(path, recursive: true);

        Assert.Single(selector.ManualPaths());
        Assert.Empty(selector.All());
    }

    [Fact]
    public void Folder_without_a_known_game_is_rejected()
    {
        var empty = Path.Combine(_root, "empty");
        Directory.CreateDirectory(empty);

        Assert.False(NewSelector().Add(empty));
        Assert.Empty(NewSelector().ManualPaths());
    }

    [Fact]
    public void Same_folder_is_not_listed_twice()
    {
        var path = FakeGame(Path.Combine(_games, "hk4e_cn"));
        var selector = NewSelector();
        selector.Add(path + "/");

        Assert.Single(selector.All());
    }

    [Fact]
    public void Remove_forgets_a_manual_folder()
    {
        var path = FakeGame(_outside);
        var selector = NewSelector();
        selector.Add(path);

        Assert.True(selector.Remove(path));
        Assert.Empty(selector.All());
    }

    [Fact]
    public void Games_are_sorted_by_display_name()
    {
        FakeGame(Path.Combine(_games, "hk4e_cn"));
        FakeGame(Path.Combine(_games, "nap_cn"));

        var all = NewSelector().All();

        Assert.Equal(2, all.Count);
        Assert.Equal("原神", all[0].Installation.Game!.DisplayName);
    }
}
