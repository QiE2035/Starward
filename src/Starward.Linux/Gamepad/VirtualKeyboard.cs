using System.Runtime.InteropServices;

namespace Starward.Linux.Gamepad;

/// <summary>Something that can send a keystroke to the session: the real one writes to <c>/dev/uinput</c>.</summary>
public interface IKeyboardSink
{
    void Tap(IReadOnlyList<ushort> keys);
}


/// <summary>
/// A virtual keyboard created through <c>uinput</c>, which is how a gamepad's guide button becomes a key press.
/// This is the Linux stand-in for two Windows dependencies at once (GameInput's device enumeration and
/// <c>H.InputSimulator</c>'s injection).
/// </summary>
public sealed class VirtualKeyboard : IKeyboardSink, IDisposable
{
    private const string DevicePath = "/dev/uinput";

    // _IOW('U', n, int) = 0x40000000 | (size << 16) | ('U' << 8) | n; _IO('U', n) drops the size.
    private const uint UI_SET_EVBIT = 0x40045564;
    private const uint UI_SET_KEYBIT = 0x40045565;
    private const uint UI_DEV_CREATE = 0x00005501;
    private const uint UI_DEV_DESTROY = 0x00005502;
    private const uint UI_DEV_SETUP = 0x405c5503;

    private const ushort EV_SYN = 0x00;
    private const ushort EV_KEY = 0x01;
    private const ushort SYN_REPORT = 0x00;

    private readonly int _fd;
    private bool _created;


    private VirtualKeyboard(int fd) => _fd = fd;


    /// <summary>Opens the device; throws <see cref="IOException"/> with the errno when it cannot be opened.</summary>
    public static VirtualKeyboard Open(string devicePath = DevicePath)
    {
        int fd = Libc.open(devicePath, Libc.O_WRONLY);
        if (fd < 0)
        {
            throw new IOException($"打不开 {devicePath}（errno {Marshal.GetLastPInvokeError()}）——需要 input 组的写权限。");
        }
        return new VirtualKeyboard(fd);
    }


    /// <summary>
    /// Registers the device. <paramref name="keys"/> must list every code that will ever be sent: the kernel
    /// silently drops keys it was not told about, which is a hard failure mode to diagnose from the outside.
    /// </summary>
    public void Create(string name, IEnumerable<ushort> keys)
    {
        if (Libc.ioctl(_fd, UI_SET_EVBIT, EV_KEY) < 0)
        {
            throw new IOException("uinput 拒绝注册按键事件（UI_SET_EVBIT）。");
        }
        if (Libc.ioctl(_fd, UI_SET_EVBIT, EV_SYN) < 0)
        {
            throw new IOException("uinput 拒绝注册同步事件（UI_SET_EVBIT）。");
        }
        foreach (ushort key in keys.Distinct())
        {
            if (Libc.ioctl(_fd, UI_SET_KEYBIT, key) < 0)
            {
                throw new IOException($"uinput 拒绝注册按键码 {key}（UI_SET_KEYBIT）。");
            }
        }

        var setup = new UinputSetup
        {
            Id = new InputId { Bustype = 0x03, Vendor = 0x5357, Product = 0x0001, Version = 1 },
            Name = name,
        };
        nint buffer = Marshal.AllocHGlobal(Marshal.SizeOf<UinputSetup>());
        try
        {
            Marshal.StructureToPtr(setup, buffer, false);
            if (Libc.ioctl(_fd, UI_DEV_SETUP, (nuint)buffer) < 0)
            {
                throw new IOException("uinput 拒绝设备描述（UI_DEV_SETUP）。");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        if (Libc.ioctl(_fd, UI_DEV_CREATE, 0) < 0)
        {
            throw new IOException("uinput 拒绝创建设备（UI_DEV_CREATE）。");
        }
        _created = true;
    }


    public void Tap(IReadOnlyList<ushort> keys)
    {
        if (keys.Count == 0)
        {
            return;
        }
        foreach (ushort key in keys)
        {
            Write(EV_KEY, key, 1);
        }
        Write(EV_SYN, SYN_REPORT, 0);
        for (int i = keys.Count - 1; i >= 0; i--)
        {
            Write(EV_KEY, keys[i], 0);
        }
        Write(EV_SYN, SYN_REPORT, 0);
    }


    /// <summary>struct input_event: timeval (16 bytes on this ABI) + type + code + value.</summary>
    private const int EventSize = 24;


    private void Write(ushort type, ushort code, int value)
    {
        Span<byte> buffer = stackalloc byte[EventSize];
        buffer.Clear();
        MemoryMarshal.Write(buffer[16..], type);
        MemoryMarshal.Write(buffer[18..], code);
        MemoryMarshal.Write(buffer[20..], value);
        if (Libc.write(_fd, buffer, buffer.Length) < 0)
        {
            throw new IOException($"写入 uinput 失败（errno {Marshal.GetLastPInvokeError()}）。");
        }
    }


    public void Dispose()
    {
        if (_created)
        {
            Libc.ioctl(_fd, UI_DEV_DESTROY, 0);
            _created = false;
        }
        Libc.close(_fd);
    }


    [StructLayout(LayoutKind.Sequential)]
    internal struct InputId
    {
        public ushort Bustype;
        public ushort Vendor;
        public ushort Product;
        public ushort Version;
    }


    /// <summary><c>struct uinput_setup</c>: an <c>input_id</c>, an 80-byte name and the force-feedback count.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    internal struct UinputSetup
    {
        public InputId Id;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string Name;

        public uint ff_effects_max;
    }
}
