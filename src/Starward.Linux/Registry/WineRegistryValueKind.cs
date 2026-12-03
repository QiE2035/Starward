namespace Starward.Linux.Registry;

/// <summary>
/// Value kinds supported by the textual Wine registry format (user.reg / system.reg).
/// </summary>
public enum WineRegistryValueKind
{
    /// <summary>A quoted string, e.g. <c>"name"="value"</c>.</summary>
    String,

    /// <summary>A 32-bit little-endian integer, e.g. <c>"name"=dword:00000001</c>.</summary>
    DWord,

    /// <summary>A binary blob, e.g. <c>"name"=hex:01,02,03</c> (may span lines).</summary>
    Binary,

    /// <summary>A deleted value marker, e.g. <c>"name"=-</c>.</summary>
    Deleted,
}
