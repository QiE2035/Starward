using System.Text;

namespace Starward.Linux.Games;

/// <summary>Result of a channel rewrite, kept small so callers can log exactly what happened.</summary>
public sealed record ChannelChange(int? OldChannel, int NewChannel, string? BackupPath);

/// <summary>
/// Reads and edits the game's <c>config.ini</c> while touching the fewest bytes possible.
/// </summary>
/// <remarks>
/// Switching region is a one-line edit: <c>channel=1</c> is the official client, <c>14</c> the
/// Bilibili one. The file also carries empty values (<c>downloading_mode=</c>) and a plugin list
/// that a full parse-and-rewrite would reorder or drop, so this type never round-trips the file:
/// it finds the line, replaces it, and copies the original to a timestamped backup first.
/// </remarks>
public static class GameConfigIni
{
    private const string GeneralSection = "General";

    public static string? ReadValue(string path, string section, string key)
    {
        var (lines, _) = ReadLines(path);
        string? current = null;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (TryParseSection(trimmed, out var name))
            {
                current = name;
                continue;
            }

            if (current is null || !string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryParseKey(trimmed, out var lineKey, out var value) &&
                string.Equals(lineKey, key, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    public static int? ReadChannel(string path) =>
        int.TryParse(ReadValue(path, GeneralSection, "channel"), out var channel) ? channel : null;

    /// <summary>
    /// Replace the <c>channel</c> value inside <c>[General]</c>, keeping every other byte intact.
    /// </summary>
    public static ChannelChange SetChannel(string path, int channel, DateTimeOffset? timestamp = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(channel);

        var bytes = File.ReadAllBytes(path);
        var encoding = DetectEncoding(bytes, out var preambleLength);
        var (lines, terminators) = SplitLines(encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength));

        int? old = null;
        int sectionStart = -1;
        int target = -1;
        string? currentSection = null;

        for (int i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (TryParseSection(trimmed, out var name))
            {
                currentSection = name;
                if (sectionStart < 0 && string.Equals(name, GeneralSection, StringComparison.OrdinalIgnoreCase))
                {
                    sectionStart = i;
                }
                continue;
            }

            if (!string.Equals(currentSection, GeneralSection, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryParseKey(trimmed, out var key, out var value) && string.Equals(key, "channel", StringComparison.OrdinalIgnoreCase))
            {
                target = i;
                old = int.TryParse(value, out var parsed) ? parsed : null;
                break;
            }
        }

        if (target >= 0)
        {
            var indent = lines[target][..(lines[target].Length - lines[target].TrimStart().Length)];
            lines[target] = indent + "channel=" + channel;
        }
        else
        {
            if (sectionStart < 0)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)} has no [{GeneralSection}] section to write channel into.");
            }

            lines.Insert(sectionStart + 1, "channel=" + channel);
            terminators.Insert(sectionStart + 1, terminators[sectionStart]);
        }

        var backupPath = path + ".starward-" + (timestamp ?? DateTimeOffset.Now).ToString("yyyyMMddHHmmss") + ".bak";
        File.Copy(path, backupPath, overwrite: false);

        var rebuilt = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            rebuilt.Append(lines[i]).Append(terminators[i]);
        }

        var output = new byte[preambleLength + encoding.GetByteCount(rebuilt.ToString())];
        bytes.AsSpan(0, preambleLength).CopyTo(output);
        encoding.GetBytes(rebuilt.ToString(), 0, rebuilt.Length, output, preambleLength);

        // Truncating write keeps the inode and its permission bits intact.
        File.WriteAllBytes(path, output);

        return new ChannelChange(old, channel, backupPath);
    }

    private static (List<string> Lines, List<string> Terminators) ReadLines(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var encoding = DetectEncoding(bytes, out var preambleLength);
        return SplitLines(encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength));
    }

    /// <summary>Split on CRLF/LF/CR while remembering which terminator each line used.</summary>
    private static (List<string> Lines, List<string> Terminators) SplitLines(string text)
    {
        var lines = new List<string>();
        var terminators = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('\r' or '\n'))
            {
                continue;
            }

            lines.Add(text[start..i]);
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                terminators.Add("\r\n");
                i++;
            }
            else
            {
                terminators.Add(text[i].ToString());
            }
            start = i + 1;
        }

        if (start < text.Length || (lines.Count == 0 && text.Length == 0))
        {
            lines.Add(text[start..]);
            terminators.Add("");
        }

        return (lines, terminators);
    }

    private static Encoding DetectEncoding(byte[] bytes, out int preambleLength)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            preambleLength = 3;
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            preambleLength = 2;
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        }

        preambleLength = 0;
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }

    private static bool TryParseSection(string trimmed, out string name)
    {
        if (trimmed.Length > 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            name = trimmed[1..^1].Trim();
            return true;
        }

        name = "";
        return false;
    }

    private static bool TryParseKey(string trimmed, out string key, out string value)
    {
        int index = trimmed.IndexOf('=');
        if (index <= 0 || trimmed.StartsWith(';') || trimmed.StartsWith('#'))
        {
            key = "";
            value = "";
            return false;
        }

        key = trimmed[..index].Trim();
        value = trimmed[(index + 1)..].Trim();
        return true;
    }
}
