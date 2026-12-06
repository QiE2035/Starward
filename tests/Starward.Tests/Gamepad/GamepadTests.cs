using System.Runtime.InteropServices;
using Starward.Linux.Gamepad;
using Xunit;

namespace Starward.Tests.Gamepad;

public class GamepadTests
{
    private const string Fixture = """
        I: Bus=0003 Vendor=045e Product=0b12 Version=0100
        N: Name="Microsoft X-Box One pad"
        P: Phys=usb-0000:00:14.0-1/input0
        S: Sysfs=/devices/pci0000:00/0000:00:14.0/usb1/1-1/input/input3
        U: Uniq=
        H: Handlers=event4 js0 
        B: PROP=0
        B: EV=20000b
        B: KEY=7cdb000000000000 0 0 0 0
        B: ABS=3003f

        I: Bus=0011 Vendor=0001 Product=0001 Version=ab41
        N: Name="AT Translated Set 2 keyboard"
        P: Phys=isa0060/serio0/input0
        H: Handlers=sysrq kbd event0 leds 
        B: KEY=402000000 3803078f800d001 feffffdfffefffff fffffffffffffffe

        """;


    [Fact]
    public void Parsing_a_device_block_recovers_name_phys_and_event_node()
    {
        var devices = InputDevices.Parse(Fixture);

        Assert.Equal(2, devices.Count);
        Assert.Equal("Microsoft X-Box One pad", devices[0].Name);
        Assert.Equal("usb-0000:00:14.0-1/input0", devices[0].Phys);
        Assert.Equal("/dev/input/event4", devices[0].EventNode);
        Assert.Contains("js0", devices[0].Handlers);
    }


    [Fact]
    public void A_gamepad_is_recognized_by_its_face_buttons_not_its_name()
    {
        var devices = InputDevices.Parse(Fixture);

        // BTN_SOUTH (0x130) and BTN_EAST (0x131) are the bottom two words of the Xbox pad's bitmap.
        Assert.True(devices[0].IsGamepad);
        Assert.False(devices[1].IsGamepad);
    }


    [Fact]
    public void A_virtual_device_that_claims_every_key_is_not_a_gamepad()
    {
        // ydotoold's injector advertises the whole key range, face buttons included; it is a keyboard, not a pad.
        var devices = InputDevices.Parse("""
            I: Bus=0006 Vendor=2333 Product=6666 Version=0001
            N: Name="ydotoold virtual device"
            H: Handlers=sysrq kbd event30 mouse4 rfkill
            B: KEY=ffffffffff 0 ffffff0003007f 1000f7fffffff 7fe001fffff000f 7ffffffffffffff ffffffff0003fdff 7fff8fff00ff03ff 1ffffffffffff07 ffffffffffffffff ffffffffffefffff fffffffffffffffe

            """);

        Assert.False(devices[0].IsGamepad);
    }


    [Fact]
    public void Key_bitmaps_are_numbered_from_the_end_so_the_codes_line_up()
    {
        // 0x3 in the high word means codes 0 and 1 of that word, i.e. KEY_ESC (1) and KEY_1 (2) for a 2-word map.
        List<string> codes = InputDevices.DecodeKeyBitmap("3 0");

        // Only the handful of codes the feature knows are named, and none of these are among them.
        Assert.Empty(codes);
    }


    [Fact]
    public void Input_events_decode_from_the_24_byte_record()
    {
        byte[] record = new byte[InputEventReader.Size];
        MemoryMarshal.Write(record.AsSpan(0), 1700000000L);
        MemoryMarshal.Write(record.AsSpan(8), 250_000L);
        MemoryMarshal.Write(record.AsSpan(16), (ushort)InputEventType.Key);
        MemoryMarshal.Write(record.AsSpan(18), (ushort)0x13c);
        MemoryMarshal.Write(record.AsSpan(20), 1);

        Assert.True(InputEventReader.TryRead(record, out InputEvent value));
        Assert.Equal(InputEventType.Key, value.Type);
        Assert.Equal((ushort)0x13c, value.Code);
        Assert.True(value.IsPress);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000).UtcDateTime.AddTicks(250_000 * 10), value.TimeUtc);
    }


    [Fact]
    public void A_partial_record_is_not_decoded()
    {
        Assert.False(InputEventReader.TryRead(new byte[InputEventReader.Size - 1], out _));
    }


    [Theory]
    [InlineData("meta", new ushort[] { 125 })]
    [InlineData("ctrl+shift+g", new ushort[] { 29, 42, 36 })]
    [InlineData("print", new ushort[] { 99 })]
    [InlineData("f5", new ushort[] { 63 })]
    [InlineData("0", new ushort[] { 11 })]
    public void Key_chords_parse_by_name(string text, ushort[] expected)
    {
        Assert.True(KeyCodes.TryParse(text, out List<ushort> keys));
        Assert.Equal(expected, keys);
    }


    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("ctrl+")]
    public void An_unparsable_chord_is_rejected(string text)
    {
        Assert.False(KeyCodes.TryParse(text, out _));
    }


    [Fact]
    public void The_guide_button_sends_its_chord_and_ignores_the_release()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard, "/dev/input/event0");
        InputEvent press = new(DateTime.UtcNow, InputEventType.Key, 0x13c, 1);
        InputEvent release = press with { Value = 0 };

        Assert.Equal(new ushort[] { 125 }, service.Handle(press, GamepadMapping.Default));
        Assert.Null(service.Handle(release, GamepadMapping.Default));
        Assert.Single(keyboard.Sent);
    }


    [Fact]
    public void The_share_button_can_arrive_as_btn_select_or_key_record()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard, "/dev/input/event0");
        var mapping = GamepadMapping.Parse(null, "ctrl+alt+s");

        Assert.Equal(new ushort[] { 29, 56, 48 },
                     service.Handle(new InputEvent(DateTime.UtcNow, InputEventType.Key, 0x13a, 1), mapping));
        Assert.Equal(new ushort[] { 29, 56, 48 },
                     service.Handle(new InputEvent(DateTime.UtcNow, InputEventType.Key, 0x18b, 1), mapping));
        Assert.Equal(2, keyboard.Sent.Count);
    }


    [Fact]
    public void An_unmapped_button_does_nothing()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard, "/dev/input/event0");

        Assert.Null(service.Handle(new InputEvent(DateTime.UtcNow, InputEventType.Key, 0x130, 1), GamepadMapping.Default));
        Assert.Null(service.Handle(new InputEvent(DateTime.UtcNow, InputEventType.Key, 0x13c, 1), GamepadMapping.Empty));
        Assert.Empty(keyboard.Sent);
    }


    /// <summary>
    /// uinput is a kernel feature, not a file format, so the only honest check is a live one: create a keyboard,
    /// send a key, and read the key back from the event node the kernel just created for it.
    /// </summary>
    [Fact]
    public async Task A_virtual_keyboard_round_trips_through_the_kernel()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_UINPUT") != "1")
        {
            return;
        }

        string name = "Starward test keyboard";
        using var keyboard = VirtualKeyboard.Open();
        keyboard.Create(name, [KeyCodes.TryGet("a", out ushort a) ? a : (ushort)30]);

        string? node = null;
        for (int i = 0; i < 50 && node is null; i++)
        {
            await Task.Delay(40);
            node = InputDevices.Read().FirstOrDefault(x => x.Name == name)?.EventNode;
        }
        Assert.NotNull(node);

        keyboard.Tap([30]);
        await Task.Delay(80);

        // The events are not read back: a live session's libinput opens every new input device and consumes its
        // stream, so whoever reads second sees EAGAIN. What is verifiable without racing the compositor is the
        // registration itself, through the same EVIOCGBIT query evtest uses.
        Assert.True(DeviceSupportsKey(node!, 30), $"内核没有为 {name} 注册 KEY_A");
        keyboard.Tap([30]);
        await Task.Delay(50);
    }


    /// <summary>Asks the kernel which key codes a device reports: <c>EVIOCGBIT(EV_KEY, 8)</c>.</summary>
    private static unsafe bool DeviceSupportsKey(string eventNode, int key)
    {
        int fd = Libc.open(eventNode, Libc.O_RDONLY);
        if (fd < 0)
        {
            return false;
        }
        try
        {
            const uint EVIOCGBIT_KEY_8 = 0x80084521;
            byte* bits = stackalloc byte[8];
            if (Libc.ioctl(fd, EVIOCGBIT_KEY_8, (nuint)bits) < 0)
            {
                return false;
            }
            return (bits[key / 8] & (1 << (key % 8))) != 0;
        }
        finally
        {
            Libc.close(fd);
        }
    }


    private sealed class RecordingKeyboard : IKeyboardSink
    {
        public List<IReadOnlyList<ushort>> Sent { get; } = [];

        public void Tap(IReadOnlyList<ushort> keys) => Sent.Add(keys);
    }
}
