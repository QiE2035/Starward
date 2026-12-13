using System.Text;

namespace Starward.Linux.Registry;

/// <summary>
/// In-process reader/writer for Wine's textual registry files
/// (<c>user.reg</c>, <c>system.reg</c>, and <c>.reg</c> exports).
/// </summary>
/// <remarks>
/// The parser keeps the original text and only regenerates sections that were modified,
/// so unrelated keys, comments, and formatting survive a read/write cycle.
/// </remarks>
public sealed class WineRegistryFile
{
    private readonly List<WineRegistrySection> _sections = new();
    private readonly string _source;

    private WineRegistryFile(string source)
    {
        _source = source;
    }

    /// <summary>All sections in file order.</summary>
    public IReadOnlyList<WineRegistrySection> Sections => _sections;

    public static WineRegistryFile Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    public static WineRegistryFile Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var file = new WineRegistryFile(source);
        file.ParseCore();
        return file;
    }

    /// <summary>
    /// Find a section by key, comparing names after unescaping.
    /// </summary>
    /// <remarks>
    /// Callers pass plain names (<c>Software\miHoYo\原神</c>) while the file stores escaped ones
    /// (<c>Software\miHoYo\S9fy5e</c>), so both sides are normalised before comparing.
    /// </remarks>
    public WineRegistrySection? FindSection(string key)
    {
        string wanted = WineRegistryText.UnescapeKey(key);
        return _sections.FirstOrDefault(x =>
            string.Equals(WineRegistryText.UnescapeKey(x.Key), wanted, StringComparison.OrdinalIgnoreCase));
    }

    public WineRegistrySection GetOrAddSection(string key)
    {
        var section = FindSection(key);
        if (section is not null)
        {
            return section;
        }

        section = new WineRegistrySection(
            key,
            " " + DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            string.Empty,
            _source.Length,
            _source.Length)
        {
            RawText = string.Empty,
            IsDirty = true,
        };
        _sections.Add(section);
        return section;
    }

    public string? GetString(string key, string name) => FindSection(key)?.GetString(name);

    public uint? GetDWord(string key, string name) => FindSection(key)?.GetDWord(name);

    public byte[]? GetBinary(string key, string name) => FindSection(key)?.GetBinary(name);

    public void SetString(string key, string name, string value)
    {
        var section = GetOrAddSection(key);
        section.Add(new WineRegistryValue(name, WineRegistryValueKind.String, string.Empty)
        {
            StringValue = value,
        });
    }

    public void SetDWord(string key, string name, uint value)
    {
        var section = GetOrAddSection(key);
        section.Add(new WineRegistryValue(name, WineRegistryValueKind.DWord, string.Empty)
        {
            DWordValue = value,
        });
    }

    public void SetBinary(string key, string name, byte[] value)
    {
        var section = GetOrAddSection(key);
        section.Add(new WineRegistryValue(name, WineRegistryValueKind.Binary, string.Empty)
        {
            BinaryValue = value,
        });
    }

    public bool DeleteValue(string key, string name) => FindSection(key)?.Remove(name) ?? false;

    /// <summary>Raw text of a whole section, including its header line.</summary>
    public string? GetSectionRaw(string key) => FindSection(key)?.RawText;

    /// <summary>
    /// Replaces a whole section with the given raw text (used for account snapshots).
    /// The replacement must start with a <c>[Key]</c> header line and be parseable.
    /// </summary>
    public void ReplaceSectionRaw(string key, string rawText)
    {
        ArgumentNullException.ThrowIfNull(rawText);
        var probe = Parse(rawText);
        var probeSection = probe.FindSection(key)
            ?? throw new ArgumentException($"The replacement text does not contain a section '{key}'.", nameof(rawText));

        var existing = FindSection(key);
        if (existing is not null)
        {
            existing.RawText = probeSection.RawText;
            existing.HeaderSuffix = probeSection.HeaderSuffix;
            existing.PrefixLines = probeSection.PrefixLines;
            existing.IsDirty = false;
            // Values are stale after a raw replacement; re-read them lazily on next Parse.
            existing.ReplaceValues(probeSection.Values);
            return;
        }

        // New section: append verbatim at the end of the file.
        var section = new WineRegistrySection(key, probeSection.HeaderSuffix, probeSection.PrefixLines, _source.Length, _source.Length)
        {
            RawText = probeSection.RawText,
            IsDirty = false,
        };
        section.ReplaceValues(probeSection.Values);
        _sections.Add(section);
    }

    /// <summary>Serializes the file, regenerating only modified sections.</summary>
    public string Serialize()
    {
        var builder = new StringBuilder(_source.Length + 256);
        var cursor = 0;
        foreach (var section in _sections)
        {
            if (section.Start > cursor)
            {
                builder.Append(_source, cursor, section.Start - cursor);
            }

            if (section.IsDirty)
            {
                if (builder.Length > 0 && builder[^1] != '\n')
                {
                    builder.Append('\n');
                }

                builder.Append(section.Regenerate());
            }
            else
            {
                builder.Append(section.RawText);
            }

            cursor = Math.Max(cursor, section.End);
        }

        if (cursor < _source.Length)
        {
            builder.Append(_source, cursor, _source.Length - cursor);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Writes the registry file atomically. The previous content is copied to
    /// <c>&lt;path&gt;.bak</c> and the new content is re-parsed before the swap.
    /// </summary>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var text = Serialize();

        // Never write a file that we cannot read back.
        _ = Parse(text);

        WriteAtomic(path, text);
    }

    /// <summary>
    /// Removes a key and every key below it, then writes the file back. Returns false when nothing matched,
    /// so callers can honour <c>throwOnMissingSubKey: false</c>.
    /// </summary>
    public bool RemoveSectionTree(string key, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentException.ThrowIfNullOrEmpty(path);
        // Section keys are already unescaped by the parser; the caller passes a plain name as well.
        // Unescaping either side again would eat the separators (\C, \S, ...) and match nothing.
        string childPrefix = key + @"\";
        var doomed = _sections
            .Where(section => section.Key.Equals(key, StringComparison.OrdinalIgnoreCase)
                              || section.Key.StartsWith(childPrefix, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (doomed.Count == 0)
        {
            return false;
        }

        // Cut the matched spans out of the original text: everything else stays byte for byte.
        var builder = new StringBuilder(_source.Length);
        var cursor = 0;
        foreach (var section in doomed)
        {
            if (section.Start > cursor)
            {
                builder.Append(_source, cursor, section.Start - cursor);
            }
            cursor = Math.Max(cursor, section.End);
        }
        if (cursor < _source.Length)
        {
            builder.Append(_source, cursor, _source.Length - cursor);
        }

        string text = builder.ToString();
        _ = Parse(text);
        WriteAtomic(path, text);
        return true;
    }

    private static void WriteAtomic(string path, string text)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        // 这里从不创建目录：pfx/ 只能由 Proton 建。我们造出来的 pfx 只有 user.reg，Proton 之后
        // 会把它当半成品前缀，游戏读不到自己的设置（status.md F86）。
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Registry file directory does not exist: {directory}. A Wine prefix is created by Proton, not by the registry writer.");
        }

        if (File.Exists(path))
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }

        var temp = path + ".tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, path, overwrite: true);
    }

    private void ParseCore()
    {
        var lines = SplitLines(_source);
        var index = 0;
        while (index < lines.Count)
        {
            var line = lines[index];
            if (!TryParseHeader(line.Text, out var key, out var suffix))
            {
                index++;
                continue;
            }

            var start = line.Start;
            var headerIndex = index;
            index++;
            var prefixStart = index;
            while (index < lines.Count && !TryParseHeader(lines[index].Text, out _, out _))
            {
                index++;
            }

            var end = index < lines.Count ? lines[index].Start : _source.Length;
            var section = new WineRegistrySection(key, suffix, string.Empty, start, end)
            {
                RawText = _source[start..end],
            };

            // Prefix lines: everything between the header and the first value line
            // (mostly #time=..., but also comments/blank lines).
            var valueStart = index;
            for (var i = prefixStart; i < index; i++)
            {
                if (IsValueLine(lines[i].Text))
                {
                    valueStart = i;
                    break;
                }

                valueStart = i + 1;
            }

            var prefixBuilder = new StringBuilder();
            for (var i = prefixStart; i < valueStart; i++)
            {
                prefixBuilder.Append(lines[i].Text).Append('\n');
            }

            section.PrefixLines = prefixBuilder.ToString();

            var i2 = valueStart;
            while (i2 < index)
            {
                if (TryParseValue(lines, i2, index, out var value, out var consumed))
                {
                    section.AddParsed(value);
                    i2 += consumed;
                }
                else
                {
                    i2++;
                }
            }

            _sections.Add(section);
        }
    }

    private static bool TryParseHeader(string line, out string key, out string suffix)
    {
        key = string.Empty;
        suffix = string.Empty;
        var trimmed = line.AsSpan().TrimEnd('\r');
        if (trimmed.Length < 3 || trimmed[0] != '[')
        {
            return false;
        }

        var close = trimmed.LastIndexOf(']');
        if (close <= 1)
        {
            return false;
        }

        var rawKey = trimmed[1..close].ToString();
        key = WineRegistryText.UnescapeKey(rawKey);
        suffix = trimmed[(close + 1)..].ToString();
        return true;
    }

    private static bool IsValueLine(string line)
    {
        var trimmed = line.AsSpan().TrimStart();
        return trimmed.StartsWith("@=", StringComparison.Ordinal) || trimmed.StartsWith("\"", StringComparison.Ordinal);
    }

    private static bool TryParseValue(
        IReadOnlyList<LineInfo> lines,
        int index,
        int sectionEnd,
        out WineRegistryValue value,
        out int consumed)
    {
        value = null!;
        consumed = 1;
        var text = lines[index].Text.TrimEnd('\r');
        if (text.Length == 0 || text[0] == ';' || text[0] == '#')
        {
            return false;
        }

        string name;
        string rest;
        if (text.StartsWith("@=", StringComparison.Ordinal))
        {
            name = string.Empty;
            rest = text[2..];
        }
        else if (text[0] == '"')
        {
            var (parsedName, afterName) = ParseQuoted(text, 1);
            if (afterName >= text.Length || text[afterName] != '=')
            {
                return false;
            }

            name = parsedName;
            rest = text[(afterName + 1)..];
        }
        else
        {
            return false;
        }

        WineRegistryValueKind kind;
        if (rest.StartsWith("dword:", StringComparison.OrdinalIgnoreCase))
        {
            kind = WineRegistryValueKind.DWord;
        }
        else if (rest.StartsWith("hex:", StringComparison.OrdinalIgnoreCase))
        {
            kind = WineRegistryValueKind.Binary;
            var builder = new StringBuilder(rest);
            while (builder.Length > 0 && builder[^1] == '\\' && index + consumed < sectionEnd)
            {
                var next = lines[index + consumed].Text.TrimEnd('\r');
                builder.Length--; // drop trailing backslash
                builder.Append(' ').Append(next.TrimStart());
                consumed++;
            }

            rest = builder.ToString();
        }
        else if (rest == "-")
        {
            kind = WineRegistryValueKind.Deleted;
        }
        else if (rest.StartsWith('"'))
        {
            kind = WineRegistryValueKind.String;
            var inner = rest.Length >= 2 && rest[^1] == '"' ? rest[1..^1] : rest[1..];
            value = new WineRegistryValue(name, kind, rest)
            {
                StringValue = WineRegistryText.UnescapeString(inner),
            };
            return true;
        }
        else
        {
            return false;
        }

        value = new WineRegistryValue(name, kind, rest);
        return true;
    }

    private static (string Value, int NextIndex) ParseQuoted(string text, int start)
    {
        var builder = new StringBuilder();
        for (var i = start; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '\\' && i + 1 < text.Length)
            {
                builder.Append(ch).Append(text[++i]);
                continue;
            }

            if (ch == '"')
            {
                return (WineRegistryText.UnescapeString(builder.ToString()), i + 1);
            }

            builder.Append(ch);
        }

        return (builder.ToString(), text.Length);
    }

    private static List<LineInfo> SplitLines(string source)
    {
        var lines = new List<LineInfo>();
        var start = 0;
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] == '\n')
            {
                lines.Add(new LineInfo(source[start..i], start));
                start = i + 1;
            }
        }

        if (start <= source.Length)
        {
            lines.Add(new LineInfo(source[start..], start));
        }

        return lines;
    }

    private readonly record struct LineInfo(string Text, int Start);
}
