using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Silk.NET.SDL;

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
/// and simulates input through <c>H.InputSimulator</c>; here SDL reports which button was pressed and
/// <c>uinput</c> is the output, so no button decoding is hand-written.
/// </summary>
public sealed class GamepadGuideService
{
    private readonly IKeyboardSink _keyboard;


    public GamepadGuideService(IKeyboardSink keyboard)
    {
        _keyboard = keyboard;
    }


    /// <summary>Handles one button press; returns the chord that was sent, or null.</summary>
    public IReadOnlyList<ushort>? Handle(GameControllerButton button, GamepadMapping mapping)
    {
        IReadOnlyList<ushort> keys = button switch
        {
            GameControllerButton.ControllerButtonGuide => mapping.GuideKeys,
            GameControllerButton.ControllerButtonBack or GameControllerButton.ControllerButtonMisc1 => mapping.ShareKeys,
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
    /// Polls SDL until cancelled. The 8 ms nap keeps an idle gamepad from spinning a core, and SDL's event queue
    /// is the same one the rest of the session sees, so no device node has to be opened (or permission fought over).
    /// </summary>
    public async Task RunAsync(GamepadMapping mapping, CancellationToken cancellationToken = default)
    {
        Sdl sdl = SdlGamepads.BeginReading();
        try
        {
            Event evt = default;
            while (!cancellationToken.IsCancellationRequested)
            {
                unsafe
                {
                    while (sdl.PollEvent(&evt) == 1)
                    {
                        if (evt.Type == (uint)EventType.Controllerbuttondown)
                        {
                            Handle((GameControllerButton)evt.Cbutton.Button, mapping);
                        }
                    }
                }
                await Task.Delay(8, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            SdlGamepads.EndReading();
        }
    }
}
