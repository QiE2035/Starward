using System.Runtime.InteropServices;
using System.Runtime.InteropServices;

namespace Starward.Linux.Gamepad;

/// <summary>Maps the Linux <c>KEY_*</c> codes this feature can send, by the name a user would type.</summary>
public static class KeyCodes
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 29,
        ["shift"] = 42,
        ["alt"] = 56,
        ["meta"] = 125,
        ["super"] = 125,
        ["win"] = 125,
        ["space"] = 57,
        ["enter"] = 28,
        ["esc"] = 1,
        ["tab"] = 15,
        ["print"] = 99,
        ["sysrq"] = 99,
        ["f1"] = 59,
        ["f2"] = 60,
        ["f3"] = 61,
        ["f4"] = 62,
        ["f5"] = 63,
        ["f6"] = 64,
        ["f7"] = 65,
        ["f8"] = 66,
        ["f9"] = 67,
        ["f10"] = 68,
        ["f11"] = 87,
        ["f12"] = 88,
    };


    /// <summary>
    /// <c>KEY_A</c>..<c>KEY_Z</c> and <c>KEY_1</c>..<c>KEY_0</c> are consecutive, so they are arithmetic rather
    /// than a table.
    /// </summary>
    public static bool TryGet(string name, out ushort code)
    {
        if (Named.TryGetValue(name, out code))
        {
            return true;
        }
        if (name.Length == 1)
        {
            char c = char.ToLowerInvariant(name[0]);
            if (c is >= 'a' and <= 'z')
            {
                code = (ushort)(30 + (c - 'a'));
                return true;
            }
            if (c == '0')
            {
                code = 11;
                return true;
            }
            if (c is >= '1' and <= '9')
            {
                code = (ushort)(2 + (c - '1'));
                return true;
            }
        }
        code = 0;
        return false;
    }


    /// <summary>
    /// Parses a chord such as <c>meta</c>, <c>ctrl+shift+g</c> or <c>print</c>. Modifiers keep their order so the
    /// press and the release mirror each other.
    /// </summary>
    public static bool TryParse(string? text, out List<ushort> keys)
    {
        keys = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        // "ctrl+" is a typo, not "ctrl": a chord that ends on a separator has a key missing.
        if (text.TrimEnd().EndsWith('+'))
        {
            return false;
        }
        foreach (string part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TryGet(part, out ushort code))
            {
                keys = [];
                return false;
            }
            if (!keys.Contains(code))
            {
                keys.Add(code);
            }
        }
        return keys.Count > 0;
    }
}


/// <summary>What a gamepad button does: which chord to send, and whether it does anything at all.</summary>
public sealed record GamepadMapping(IReadOnlyList<ushort> GuideKeys, IReadOnlyList<ushort> ShareKeys)
{
    public static readonly GamepadMapping Empty = new([], []);

    /// <summary>
    /// The defaults follow what the two buttons are for: the guide button opens the shell's launcher (the Super
    /// key on Linux), the share button takes a screenshot.
    /// </summary>
    public static GamepadMapping Default { get; } = new([125], [99]);


    public static GamepadMapping Parse(string? guide, string? share)
    {
        KeyCodes.TryParse(guide, out List<ushort> guideKeys);
        KeyCodes.TryParse(share, out List<ushort> shareKeys);
        if (guideKeys.Count == 0 && shareKeys.Count == 0)
        {
            return Empty;
        }
        return new GamepadMapping(guideKeys, shareKeys);
    }


    public IEnumerable<ushort> AllKeys => GuideKeys.Concat(ShareKeys).Distinct();
}


/// <summary>
/// Turns the guide and share buttons into keystrokes. The Windows version needs GameInput plus a redistributable
/// and simulates input through <c>H.InputSimulator</c>; here the kernel's <c>evdev</c> stream is the input and
/// <c>uinput</c> is the output, so the whole feature needs no dependency at all.
/// </summary>
public sealed class GamepadGuideService
{
    private const ushort BtnMode = 0x13c;
    private const ushort BtnSelect = 0x13a;
    private const ushort KeyRecord = 0x18b;

    private readonly IKeyboardSink _keyboard;
    private readonly string _eventNode;


    public GamepadGuideService(IKeyboardSink keyboard, string eventNode)
    {
        _keyboard = keyboard;
        _eventNode = eventNode;
    }


    /// <summary>Handles one decoded event; returns the chord that was sent, or null.</summary>
    public IReadOnlyList<ushort>? Handle(InputEvent value, GamepadMapping mapping)
    {
        if (!value.IsPress)
        {
            return null;
        }
        IReadOnlyList<ushort> keys = value.Code switch
        {
            BtnMode => mapping.GuideKeys,
            BtnSelect or KeyRecord => mapping.ShareKeys,
            _ => [],
        };
        if (keys.Count == 0)
        {
            return null;
        }
        _keyboard.Tap(keys);
        return keys;
    }


    /// <summary>
    /// Reads the device until cancelled. Opened non-blocking: an idle gamepad must not park a thread, and the
    /// poll loop is what makes <paramref name="cancellationToken"/> observable at all.
    /// </summary>
    public async Task RunAsync(GamepadMapping mapping, CancellationToken cancellationToken = default)
    {
        int fd = Libc.open(_eventNode, Libc.O_RDONLY | Libc.O_NONBLOCK);
        if (fd < 0)
        {
            throw new IOException($"打不开 {_eventNode}（errno {Marshal.GetLastPInvokeError()}）——需要在 input 组里。");
        }
        try
        {
            byte[] buffer = new byte[InputEventReader.Size * 16];
            while (!cancellationToken.IsCancellationRequested)
            {
                nint read = Libc.read(fd, buffer, buffer.Length);
                if (read < InputEventReader.Size)
                {
                    await Task.Delay(8, cancellationToken).ConfigureAwait(false);
                    continue;
                }
                foreach (InputEvent value in InputEventReader.ReadAll(buffer.AsSpan(0, (int)read)))
                {
                    Handle(value, mapping);
                }
            }
        }
        finally
        {
            Libc.close(fd);
        }
    }
}
