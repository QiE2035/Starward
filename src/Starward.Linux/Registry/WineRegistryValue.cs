namespace Starward.Linux.Registry;

/// <summary>
/// A single registry value inside a <see cref="WineRegistrySection"/>.
/// The raw text is kept so unchanged values round-trip byte-for-byte.
/// </summary>
public sealed class WineRegistryValue
{
    internal WineRegistryValue(string name, WineRegistryValueKind kind, string rawText)
    {
        Name = name;
        Kind = kind;
        RawText = rawText;
    }

    /// <summary>Value name, or an empty string for the default value (<c>@</c>).</summary>
    public string Name { get; }

    public WineRegistryValueKind Kind { get; internal set; }

    /// <summary>Raw textual representation, used when the value is not modified.</summary>
    public string RawText { get; internal set; }

    internal string? StringValue { get; set; }

    internal uint DWordValue { get; set; }

    internal byte[]? BinaryValue { get; set; }

    public string? GetString()
    {
        if (Kind != WineRegistryValueKind.String)
        {
            return null;
        }

        if (StringValue is not null)
        {
            return StringValue;
        }

        // RawText contains the value part only (after '=').
        StringValue = WineRegistryText.UnescapeString(RawText);
        return StringValue;
    }

    public uint? GetDWord()
    {
        if (Kind != WineRegistryValueKind.DWord)
        {
            return null;
        }

        if (DWordValue == 0 && !string.IsNullOrEmpty(RawText))
        {
            DWordValue = WineRegistryText.ParseDWord(RawText);
        }

        return DWordValue;
    }

    public byte[]? GetBinary()
    {
        if (Kind != WineRegistryValueKind.Binary)
        {
            return null;
        }

        BinaryValue ??= WineRegistryText.ParseHex(RawText);
        return BinaryValue;
    }
}
