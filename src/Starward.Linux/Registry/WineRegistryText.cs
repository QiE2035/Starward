using System.Globalization;
using System.Text;

namespace Starward.Linux.Registry;

/// <summary>
/// Text encoding rules for the Wine registry file format.
/// See Wine's <c>server/registry.c</c> and <c>programs/reg/reg.c</c>.
/// </summary>
internal static class WineRegistryText
{
    /// <summary>
    /// Escape a key name the way <c>wine</c> writes it: backslashes doubled, anything outside
    /// printable ASCII as <c>\xNNNN</c>.
    /// </summary>
    /// <remarks>
    /// Non-ASCII key names are not rare: every game hive is <c>Software\miHoYo\原神</c>, and wine
    /// stores it as <c>[Software\\miHoYo\\\x539f\x795e]</c>. Writing the raw CJK characters would
    /// produce a file the next <c>reg</c> call cannot match.
    /// </remarks>
    public static string EscapeKey(string key)
    {
        var builder = new StringBuilder(key.Length + 16);
        foreach (var ch in key)
        {
            switch (ch)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                default:
                    if (ch < 0x20 || ch > 0x7e)
                    {
                        builder.Append("\\x").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(ch);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    public static string UnescapeKey(string key) => Unescape(key, allowHex: true);

    public static string EscapeString(string value)
    {
        var builder = new StringBuilder(value.Length + 8);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (ch < 0x20 || ch > 0x7e)
                    {
                        builder.Append("\\x").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(ch);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    public static string UnescapeString(string value) => Unescape(value, allowHex: true);

    private static string Unescape(string value, bool allowHex)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch != '\\' || i + 1 >= value.Length)
            {
                builder.Append(ch);
                continue;
            }

            var next = value[++i];
            switch (next)
            {
                case '\\':
                    builder.Append('\\');
                    break;
                case '"':
                    builder.Append('"');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'x' when allowHex:
                    var start = i + 1;
                    var length = 0;
                    while (length < 4 && start + length < value.Length && IsHex(value[start + length]))
                    {
                        length++;
                    }

                    if (length == 0)
                    {
                        builder.Append('x');
                        break;
                    }

                    var code = int.Parse(value.AsSpan(start, length), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    builder.Append((char)code);
                    i += length;
                    break;
                default:
                    builder.Append(next);
                    break;
            }
        }

        return builder.ToString();
    }

    private static bool IsHex(char ch) =>
        ch is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    public static string FormatDWord(uint value) => "dword:" + value.ToString("x8", CultureInfo.InvariantCulture);

    public static uint ParseDWord(string text)
    {
        var span = text.AsSpan();
        if (span.StartsWith("dword:", StringComparison.OrdinalIgnoreCase))
        {
            span = span[6..];
        }

        return uint.Parse(span, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    public static string FormatHex(byte[] bytes)
    {
        var builder = new StringBuilder(bytes.Length * 3 + 8);
        builder.Append("hex:");
        const int perLine = 25;
        for (var i = 0; i < bytes.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
                if (i % perLine == 0)
                {
                    builder.Append("\\\n  ");
                }
            }

            builder.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    public static byte[] ParseHex(string text)
    {
        var span = text.AsSpan();
        if (span.StartsWith("hex:", StringComparison.OrdinalIgnoreCase))
        {
            span = span[4..];
        }

        var bytes = new List<byte>(span.Length / 3 + 1);
        var high = -1;
        foreach (var ch in span)
        {
            if (IsHex(ch))
            {
                var value = ch <= '9' ? ch - '0' : (ch | 0x20) - 'a' + 10;
                if (high < 0)
                {
                    high = value;
                }
                else
                {
                    bytes.Add((byte)((high << 4) | value));
                    high = -1;
                }
            }
            else if (ch is ',' or '\\' or ' ' or '\t' or '\r' or '\n')
            {
                // separators and continuations
            }
            else
            {
                throw new FormatException($"Unexpected character '{ch}' in hex registry value.");
            }
        }

        return bytes.ToArray();
    }

    public static string FormatValue(WineRegistryValue value)
    {
        var name = string.IsNullOrEmpty(value.Name) ? "@" : "\"" + EscapeString(value.Name) + "\"";
        return value.Kind switch
        {
            WineRegistryValueKind.String => name + "=\"" + EscapeString(value.StringValue ?? value.GetString() ?? string.Empty) + "\"",
            WineRegistryValueKind.DWord => name + "=" + FormatDWord(value.GetDWord() ?? 0),
            WineRegistryValueKind.Binary => name + "=" + FormatHex(value.BinaryValue ?? value.GetBinary() ?? Array.Empty<byte>()),
            WineRegistryValueKind.Deleted => name + "=-",
            _ => throw new InvalidOperationException($"Unknown registry value kind: {value.Kind}"),
        };
    }
}
