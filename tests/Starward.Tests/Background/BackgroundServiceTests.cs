using Starward.Linux.Background;
using Starward.Linux.Data;
using Xunit;

namespace Starward.Linux.Tests.Background;

[Collection("database")]
public class BackgroundServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-bg-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly BackgroundService _service;

    public BackgroundServiceTests()
    {
        Directory.CreateDirectory(_root);
        StarwardDatabase.SetDatabase(Directory.CreateDirectory(Path.Combine(_root, "db")).FullName);
        _service = new BackgroundService(Path.Combine(_root, "backgrounds"));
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

    private string Source(string name, byte[]? content = null)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, content ?? [1, 2, 3]);
        return path;
    }

    [Fact]
    public void Import_copies_the_picture_into_the_store()
    {
        var source = Source("wall.png", [9, 9, 9]);

        var imported = _service.Import(source);

        Assert.True(File.Exists(imported.Path));
        Assert.StartsWith(_service.Root, imported.Path);
        Assert.Equal(3, imported.Bytes);
        Assert.Equal("wall.png", imported.Name);
    }

    [Fact]
    public void Importing_the_same_content_twice_stores_one_file()
    {
        _service.Import(Source("a.png", [5, 5]));
        _service.Import(Source("b.png", [5, 5]));

        Assert.Single(_service.List());
    }

    [Fact]
    public void Video_and_unknown_types_are_rejected_with_a_reason()
    {
        var video = Source("loop.mp4", [0]);

        var error = Assert.Throws<NotSupportedException>(() => _service.Import(video));
        Assert.Contains(".mp4", error.Message);
    }

    [Fact]
    public void Missing_file_is_an_explicit_error()
    {
        Assert.Throws<FileNotFoundException>(() => _service.Import(Path.Combine(_root, "nope.png")));
    }

    [Fact]
    public void Current_selection_survives_a_new_service_instance()
    {
        var imported = _service.Import(Source("wall.jpg", [7, 7]));
        _service.Current = imported.Path;

        var reopened = new BackgroundService(Path.Combine(_root, "backgrounds"));

        Assert.Equal(imported.Path, reopened.Current);
        Assert.True(Assert.Single(reopened.List()).IsCurrent);
    }

    [Fact]
    public void Clearing_the_selection_turns_the_background_off()
    {
        var imported = _service.Import(Source("wall.webp", [4]));
        _service.Current = imported.Path;

        _service.Current = null;

        Assert.Null(_service.Current);
        Assert.False(Assert.Single(_service.List()).IsCurrent);
    }

    [Fact]
    public void Removing_the_current_picture_clears_the_selection()
    {
        var imported = _service.Import(Source("wall.bmp", [2]));
        _service.Current = imported.Path;

        Assert.True(_service.Remove(imported.Path));

        Assert.Null(_service.Current);
        Assert.Empty(_service.List());
    }
}
