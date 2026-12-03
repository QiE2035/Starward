namespace Starward.Linux.Registry;

/// <summary>
/// One <c>[Key]</c> block of a Wine registry file.
/// </summary>
public sealed class WineRegistrySection
{
    private readonly List<WineRegistryValue> _values = new();

    internal WineRegistrySection(string key, string headerSuffix, string prefixLines, int start, int end)
    {
        Key = key;
        HeaderSuffix = headerSuffix;
        PrefixLines = prefixLines;
        Start = start;
        End = end;
    }

    /// <summary>Unescaped key path, e.g. <c>Software\miHoYoSDK</c>.</summary>
    public string Key { get; }

    /// <summary>Everything after the closing bracket on the header line (usually a unix timestamp).</summary>
    public string HeaderSuffix { get; internal set; }

    /// <summary>Lines between the header and the first value, typically <c>#time=...</c>.</summary>
    public string PrefixLines { get; internal set; }

    internal int Start { get; }

    internal int End { get; }

    internal bool IsDirty { get; set; }

    public IReadOnlyList<WineRegistryValue> Values => _values;

    /// <summary>Raw text of this section, exactly as it appears in the source file.</summary>
    internal string RawText { get; set; } = string.Empty;

    public WineRegistryValue? FindValue(string name)
    {
        return _values.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public string? GetString(string name) => FindValue(name)?.GetString();

    public uint? GetDWord(string name) => FindValue(name)?.GetDWord();

    public byte[]? GetBinary(string name) => FindValue(name)?.GetBinary();

    public IReadOnlyDictionary<string, string> GetStrings()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in _values)
        {
            if (value.Kind == WineRegistryValueKind.String && value.GetString() is { } text)
            {
                result[value.Name] = text;
            }
        }

        return result;
    }

    internal void Add(WineRegistryValue value)
    {
        var existing = FindValue(value.Name);
        if (existing is not null)
        {
            _values.Remove(existing);
        }

        _values.Add(value);
        IsDirty = true;
    }

    /// <summary>Adds a value discovered while parsing; does not mark the section dirty.</summary>
    internal void AddParsed(WineRegistryValue value) => _values.Add(value);

    internal void ReplaceValues(IEnumerable<WineRegistryValue> values)
    {
        _values.Clear();
        _values.AddRange(values);
        IsDirty = false;
    }

    internal bool Remove(string name)
    {
        var existing = FindValue(name);
        if (existing is null)
        {
            return false;
        }

        _values.Remove(existing);
        IsDirty = true;
        return true;
    }

    internal string Regenerate()
    {
        var builder = new System.Text.StringBuilder();
        builder.Append('[').Append(WineRegistryText.EscapeKey(Key)).Append(']').Append(HeaderSuffix).Append('\n');
        if (!string.IsNullOrEmpty(PrefixLines))
        {
            builder.Append(PrefixLines);
            if (!PrefixLines.EndsWith('\n'))
            {
                builder.Append('\n');
            }
        }

        foreach (var value in _values)
        {
            builder.Append(WineRegistryText.FormatValue(value)).Append('\n');
        }

        return builder.ToString();
    }
}
