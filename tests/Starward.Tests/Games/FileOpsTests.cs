using System;
using System.IO;
using System.Threading.Tasks;
using Starward.Linux.Games;
using Xunit;

namespace Starward.Tests.Games;

/// <summary>
/// These are the two primitives the installer borrows from the kernel on Windows. Each case works in its own
/// temp folder and checks the property that matters: the link shares an inode (so unlinking the source leaves
/// the target readable), and the fallback still produces a byte-identical file.
/// </summary>
public class FileOpsTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "sw-fileops-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }


    [Fact]
    public async Task A_link_shares_the_inode_so_removing_the_source_keeps_the_target()
    {
        string source = Path.Combine(_root, "source.bin");
        string target = Path.Combine(_root, "nested", "target.bin");
        await File.WriteAllTextAsync(source, "chunk-bytes");

        bool linked = await FileOps.TryLinkOrCopyAsync(source, target);

        Assert.True(linked);
        Assert.True(File.Exists(target));
        File.Delete(source);
        Assert.Equal("chunk-bytes", await File.ReadAllTextAsync(target));
    }


    [Fact]
    public async Task The_target_is_replaced_when_it_already_exists()
    {
        string source = Path.Combine(_root, "source.bin");
        string target = Path.Combine(_root, "target.bin");
        await File.WriteAllTextAsync(source, "new");
        await File.WriteAllTextAsync(target, "stale");

        await FileOps.TryLinkOrCopyAsync(source, target);

        Assert.Equal("new", await File.ReadAllTextAsync(target));
    }


    [Fact]
    public async Task A_missing_source_is_reported_before_anything_is_created()
    {
        string source = Path.Combine(_root, "absent.bin");
        string target = Path.Combine(_root, "target.bin");

        await Assert.ThrowsAsync<FileNotFoundException>(() => FileOps.TryLinkOrCopyAsync(source, target));
        Assert.False(File.Exists(target));
    }


    [Fact]
    public void Free_space_is_reported_for_the_root_of_a_real_path()
    {
        long? free = FileOps.FreeBytes(_root);

        Assert.NotNull(free);
        Assert.True(free > 0);
    }


    [Fact]
    public void Room_for_an_install_is_compared_against_the_free_space()
    {
        long? free = FileOps.FreeBytes(_root);
        Assert.NotNull(free);

        Assert.True(FileOps.HasRoomFor(_root, 1024, headroom: 0));
        Assert.False(FileOps.HasRoomFor(_root, free!.Value + 1024, headroom: 0));
    }


    [Fact]
    public void A_path_that_does_not_exist_yet_is_measured_at_its_volume()
    {
        // The install folder is created by the install itself, so the pre-flight check must answer for a
        // directory that is not there yet — it walks up to the nearest existing ancestor.
        string future = Path.Combine(_root, "not-yet", "created");
        long? free = FileOps.FreeBytes(future);

        Assert.NotNull(free);
        Assert.Equal(FileOps.FreeBytes(_root), free);
        Assert.False(FileOps.HasRoomFor(future, free!.Value + (1L << 40), headroom: 0));
    }
}
