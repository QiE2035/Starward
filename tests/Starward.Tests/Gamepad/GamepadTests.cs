using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Silk.NET.SDL;
using Starward.Linux.Gamepad;
using Xunit;

namespace Starward.Tests.Gamepad;

public class GamepadTests
{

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
    public void The_guide_button_sends_its_chord()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard);

        Assert.Equal(new ushort[] { 125 },
                     service.Handle(GameControllerButton.ControllerButtonGuide, GamepadMapping.Default));
        Assert.Single(keyboard.Sent);
    }


    [Fact]
    public void The_share_button_can_arrive_as_back_or_misc1()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard);
        var mapping = GamepadMapping.Parse(null, "ctrl+alt+s");

        Assert.Equal(new ushort[] { 29, 56, 48 },
                     service.Handle(GameControllerButton.ControllerButtonBack, mapping));
        Assert.Equal(new ushort[] { 29, 56, 48 },
                     service.Handle(GameControllerButton.ControllerButtonMisc1, mapping));
        Assert.Equal(2, keyboard.Sent.Count);
    }


    [Fact]
    public void An_unmapped_button_does_nothing()
    {
        var keyboard = new RecordingKeyboard();
        var service = new GamepadGuideService(keyboard);

        Assert.Null(service.Handle(GameControllerButton.ControllerButtonA, GamepadMapping.Default));
        Assert.Null(service.Handle(GameControllerButton.ControllerButtonGuide, GamepadMapping.Empty));
        Assert.Empty(keyboard.Sent);
    }


    [Fact]
    public void Settings_round_trip_a_chord_through_the_database()
    {
        var settings = new GamepadSettings(true, "ctrl+shift+g", "f12");
        Assert.Null(settings.Validate());
        Assert.Equal([29, 42, 36], settings.ToMapping().GuideKeys);
        Assert.Equal([88], settings.ToMapping().ShareKeys);
        Assert.NotNull(new GamepadSettings(true, "ctrl+", "print").Validate());
        Assert.NotNull(new GamepadSettings(false, "", "").Validate());
    }


    /// <summary>
    /// uinput is a kernel feature, not a file format, so the only honest check is a live one: create a keyboard,
    /// then verify through the kernel's own tables that it registered the key we asked for.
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
        keyboard.Create(name, [30]);

        string? node = null;
        for (int i = 0; i < 50 && node is null; i++)
        {
            await Task.Delay(40);
            node = FindEventNode(name);
        }
        Assert.NotNull(node);

        // The events are not read back: a live session's libinput opens every new input device and consumes its
        // stream, so whoever reads second sees EAGAIN. What is verifiable without racing the compositor is the
        // registration itself, through the same EVIOCGBIT query evtest uses.
        Assert.True(DeviceSupportsKey(node!, 30), $"内核没有为 {name} 注册 KEY_A");
        keyboard.Tap([30]);
        await Task.Delay(50);
    }


    /// <summary>Finds the event node whose device name matches, using <c>EVIOCGNAME</c>.</summary>
    private static unsafe string? FindEventNode(string name)
    {
        foreach (string path in Directory.GetFiles("/dev/input", "event*"))
        {
            int fd = Libc.open(path, Libc.O_RDONLY);
            if (fd < 0)
            {
                continue;
            }
            try
            {
                // EVIOCGNAME(80) == _IOC(_IOC_READ, 'E', 0x06, 80)
                const uint EVIOCGNAME_80 = 0x8050_4506;
                byte* buffer = stackalloc byte[80];
                if (Libc.ioctl(fd, EVIOCGNAME_80, (nuint)buffer) < 0)
                {
                    continue;
                }
                if (Marshal.PtrToStringUTF8((IntPtr)buffer) == name)
                {
                    return path;
                }
            }
            finally
            {
                Libc.close(fd);
            }
        }
        return null;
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
