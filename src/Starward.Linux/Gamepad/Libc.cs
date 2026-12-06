using System.Runtime.InteropServices;

namespace Starward.Linux.Gamepad;

/// <summary>
/// The libc calls <c>evdev</c> and <c>uinput</c> need. <see cref="FileStream"/> and <see cref="RandomAccess"/>
/// do not fit: event nodes are character devices that ignore file offsets, reject <c>pread</c>/<c>pwrite</c>, and
/// block on read when nothing has happened.
/// </summary>
internal static partial class Libc
{
    public const int O_RDONLY = 0x00;
    public const int O_WRONLY = 0x01;
    public const int O_NONBLOCK = 0x800;


    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int open(string path, int flags);


    [LibraryImport("libc", SetLastError = true)]
    public static partial nint read(int fd, Span<byte> buffer, nint count);


    [LibraryImport("libc", SetLastError = true)]
    public static partial nint write(int fd, ReadOnlySpan<byte> buffer, nint count);


    [LibraryImport("libc", SetLastError = true)]
    public static partial int close(int fd);


    [LibraryImport("libc", SetLastError = true, EntryPoint = "ioctl")]
    public static partial int ioctl(int fd, nuint request, nuint arg);
}
