using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Starward.Linux.Gamepad;

public enum InputEventType : ushort
{
    Synchronization = 0x00,
    Key = 0x01,
}


/// <summary>A decoded <c>struct input_event</c>: a device's raw event stream is just these back to back.</summary>
public readonly record struct InputEvent(DateTime TimeUtc, InputEventType Type, ushort Code, int Value)
{
    /// <summary>Whether this is a key press (1) rather than a release (0) or a repeat (2).</summary>
    public bool IsPress => Type == InputEventType.Key && Value == 1;
}


public static class InputEventReader
{
    /// <summary><c>struct input_event</c> on 64-bit Linux: two <c>timeval</c> longs, then type, code, value.</summary>
    public const int Size = 24;


    /// <summary>
    /// Decodes one event. Returns false when <paramref name="buffer"/> is shorter than a full record, so callers
    /// can feed a growing stream and stop at the tail.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> buffer, out InputEvent value)
    {
        if (buffer.Length < Size)
        {
            value = default;
            return false;
        }
        long seconds = MemoryMarshal.Read<long>(buffer);
        long microseconds = MemoryMarshal.Read<long>(buffer[8..]);
        ushort type = MemoryMarshal.Read<ushort>(buffer[16..]);
        ushort code = MemoryMarshal.Read<ushort>(buffer[18..]);
        int raw = MemoryMarshal.Read<int>(buffer[20..]);
        value = new InputEvent(DateTimeOffset.FromUnixTimeSeconds(seconds).AddTicks(microseconds * 10).UtcDateTime,
                               (InputEventType)type,
                               code,
                               raw);
        return true;
    }


    /// <summary>Decodes every complete record in <paramref name="buffer"/>.</summary>
    public static List<InputEvent> ReadAll(ReadOnlySpan<byte> buffer)
    {
        var events = new List<InputEvent>(buffer.Length / Size);
        for (int offset = 0; offset + Size <= buffer.Length; offset += Size)
        {
            if (TryRead(buffer[offset..], out InputEvent value))
            {
                events.Add(value);
            }
        }
        return events;
    }
}
