using System.Text.RegularExpressions;

namespace Starward.Linux.Gamepad;

/// <summary>One entry of <c>/proc/bus/input/devices</c>.</summary>
public sealed record InputDevice(string Name, string? Phys, IReadOnlyList<string> Handlers, IReadOnlyList<string> Keys)
{
    /// <summary>
    /// A gamepad reports the face buttons but no letter keys. The second half matters: <c>ydotoold</c>'s virtual
    /// device claims the entire key range, so "has BTN_SOUTH" alone would mistake the input injector for a pad.
    /// Matching on the name would also work today but breaks on the next localized vendor string.
    /// </summary>
    public bool IsGamepad => Keys.Contains("btn_south") && Keys.Contains("btn_east") && !Keys.Contains("key_a");

    /// <summary>The <c>/dev/input/eventN</c> node, when the device exposes one.</summary>
    public string? EventNode => Handlers.FirstOrDefault(x => x.StartsWith("event", StringComparison.Ordinal)) is { } name
        ? "/dev/input/" + name
        : null;
}


public static partial class InputDevices
{
    /// <summary>Parses the blocks of <c>/proc/bus/input/devices</c>.</summary>
    public static List<InputDevice> Parse(string text)
    {
        var devices = new List<InputDevice>();
        foreach (string block in text.ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            string? name = null;
            string? phys = null;
            var handlers = new List<string>();
            var keys = new List<string>();
            foreach (string rawLine in block.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("N: Name=", StringComparison.Ordinal))
                {
                    name = line["N: Name=".Length..].Trim().Trim('"');
                }
                else if (line.StartsWith("P: Phys=", StringComparison.Ordinal))
                {
                    phys = NullIfEmpty(line["P: Phys=".Length..].Trim());
                }
                else if (line.StartsWith("H: Handlers=", StringComparison.Ordinal))
                {
                    handlers.AddRange(line["H: Handlers=".Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries));
                }
                else if (line.StartsWith("B: KEY=", StringComparison.Ordinal))
                {
                    keys.AddRange(DecodeKeyBitmap(line["B: KEY=".Length..]));
                }
            }
            if (name is not null)
            {
                devices.Add(new InputDevice(name, phys, handlers, keys));
            }
        }
        return devices;
    }


    /// <summary>
    /// The KEY bitmap is printed as space separated hex words, most significant word first, so the bits have to
    /// be numbered from the end to line up with the <c>KEY_*</c> codes they stand for.
    /// </summary>
    internal static List<string> DecodeKeyBitmap(string words)
    {
        var codes = new List<string>();
        string[] parts = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index < parts.Length; index++)
        {
            if (!ulong.TryParse(parts[index], System.Globalization.NumberStyles.HexNumber, null, out ulong value))
            {
                continue;
            }
            int wordIndex = parts.Length - 1 - index;
            for (int bit = 0; bit < 64; bit++)
            {
                if ((value & (1UL << bit)) != 0)
                {
                    if (KeyNames.TryGetValue(wordIndex * 64 + bit, out string? name))
                    {
                        codes.Add(name);
                    }
                }
            }
        }
        return codes;
    }


    /// <summary>Reads the live list; returns an empty list when the file is unreadable.</summary>
    public static List<InputDevice> Read(string path = "/proc/bus/input/devices")
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
        return Parse(text);
    }


    /// <summary>Gamepads that expose an event node and are therefore usable.</summary>
    public static List<InputDevice> Gamepads(string path = "/proc/bus/input/devices")
        => Read(path).Where(x => x.IsGamepad && x.EventNode is not null).ToList();


    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;


    /// <summary>
    /// The <c>KEY_*</c> codes this feature cares about, by their <c>KEY_</c>/<c>BTN_</c> spelling. A full
    /// 500-entry table would be dead weight: only the face buttons identify a gamepad, and the guide and share
    /// keys are what get mapped.
    /// </summary>
    private static readonly Dictionary<int, string> KeyNames = new()
    {
        [0x130] = "btn_south",
        [0x131] = "btn_east",
        [0x132] = "btn_c",
        [0x133] = "btn_north",
        [0x134] = "btn_west",
        [0x136] = "btn_tl",
        [0x137] = "btn_tr",
        [0x138] = "btn_tl2",
        [0x139] = "btn_tr2",
        [0x13a] = "btn_select",
        [0x13b] = "btn_start",
        [0x13c] = "btn_mode",
        [0x13d] = "btn_thumbl",
        [0x13e] = "btn_thumbr",
        [0x18b] = "key_record",
        [0x01e] = "key_a",
    };
}
