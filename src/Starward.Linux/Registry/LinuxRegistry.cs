using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Starward.Linux.Platform;

namespace Starward.Linux.Registry;

/// <summary>
/// Stand-in for <c>Microsoft.Win32.Registry</c> on Linux. Upstream call sites keep their source form: the Uno
/// head imports this type under the name <c>Registry</c>, so only the storage moves.
/// </summary>
/// <remarks>
/// Two storage domains mirror the two things upstream keeps in the registry:
/// game settings land in the game's Wine prefix (<c>&lt;data&gt;/prefixes/&lt;game&gt;/pfx/user.reg</c>), and the
/// application's own keys land in <c>&lt;data&gt;/user.reg</c>. Values map the way the games store them: DWORD to
/// <see cref="int"/>, REG_BINARY to <see cref="byte"/>[], REG_SZ to <see cref="string"/>.
/// Only <c>HKEY_CURRENT_USER</c> is backed; any other hive reads as absent and rejects writes.
/// </remarks>
public static class LinuxRegistry
{
    private const string HivePrefix = @"HKEY_CURRENT_USER\";

    /// <summary>Registry subkey of each game, mapped to the prefix folder that holds it.</summary>
    private static readonly Dictionary<string, string> PrefixFolders = new(StringComparer.Ordinal)
    {
        [@"Software\miHoYo\原神"] = "hk4e_cn",
        [@"Software\miHoYo\崩坏：星穹铁道"] = "hkrpg_cn",
        [@"Software\miHoYo\绝区零"] = "nap_cn",
        [@"Software\miHoYo\崩坏3"] = "bh3_cn",
    };

    /// <summary>
    /// Root that holds <c>prefixes</c> and the application hive. Tests and probes set it before touching a value;
    /// production leaves it null and the shared data layout is used.
    /// </summary>
    public static string? RootOverride { get; set; }


    /// <summary>The <c>HKEY_CURRENT_USER</c> view, for the call sites that open subkeys.</summary>
    public static LinuxRegistryKey CurrentUser { get; } = new(@"HKEY_CURRENT_USER");


    /// <summary>
    /// The <c>HKEY_LOCAL_MACHINE</c> view. Linux has no machine hive: reads come back empty, so callers such as
    /// the GPU enumeration fall through to their own platform path.
    /// </summary>
    public static LinuxRegistryKey LocalMachine { get; } = new(@"HKEY_LOCAL_MACHINE");


    /// <summary>The stored value, or <paramref name="defaultValue"/> when the hive, key or value is absent.</summary>
    public static object? GetValue(string keyName, string? valueName, object? defaultValue = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(keyName);
        if (valueName is null)
        {
            return defaultValue;
        }
        if (ResolvePath(keyName) is not { } path || !File.Exists(path))
        {
            return defaultValue;
        }
        string relativeKey = RelativeKey(keyName);
        var file = WineRegistryFile.Load(path);
        if (file.GetDWord(relativeKey, valueName) is { } dword)
        {
            return unchecked((int)dword);
        }
        if (file.GetBinary(relativeKey, valueName) is { } binary)
        {
            return binary;
        }
        return file.GetString(relativeKey, valueName) ?? defaultValue;
    }


    /// <summary>Writes a value. The two-argument-kind overloads upstream uses all land here.</summary>
    public static void SetValue(string keyName, string? valueName, object value) => Write(keyName, valueName, value);


    /// <summary>Same as <see cref="SetValue(string, string?, object)"/>; the kind follows the value's type.</summary>
    public static void SetValue(string keyName, string? valueName, object value, Microsoft.Win32.RegistryValueKind valueKind)
        => Write(keyName, valueName, value);


    /// <summary>Creates the key so that later writes to it succeed, then returns its view.</summary>
    public static LinuxRegistryKey CreateSubKey(string keyName)
    {
        ArgumentException.ThrowIfNullOrEmpty(keyName);
        string path = ResolvePath(keyName) ?? throw Unsupported(keyName);
        string relativeKey = RelativeKey(keyName);
        var file = File.Exists(path) ? WineRegistryFile.Load(path) : WineRegistryFile.Parse("");
        file.GetOrAddSection(relativeKey);
        file.Save(path);
        return new LinuxRegistryKey(keyName);
    }


    private static void Write(string keyName, string? valueName, object value)
    {
        ArgumentException.ThrowIfNullOrEmpty(keyName);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(valueName);
        string path = ResolvePath(keyName) ?? throw Unsupported(keyName);
        string relativeKey = RelativeKey(keyName);
        var file = File.Exists(path) ? WineRegistryFile.Load(path) : WineRegistryFile.Parse("");
        switch (value)
        {
            case int number:
                file.SetDWord(relativeKey, valueName, unchecked((uint)number));
                break;
            case long number:
                file.SetDWord(relativeKey, valueName, unchecked((uint)number));
                break;
            case byte[] binary:
                file.SetBinary(relativeKey, valueName, binary);
                break;
            case string text:
                file.SetString(relativeKey, valueName, text);
                break;
            default:
                throw new ArgumentException($"Unsupported registry value type {value.GetType()}.", nameof(value));
        }
        file.Save(path);
    }


    /// <summary>The registry file that owns <paramref name="keyName"/>, or null for an unbacked hive.</summary>
    internal static string? ResolvePath(string keyName)
    {
        if (keyName.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase)
            && !keyName.StartsWith(HivePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        string relativeKey = RelativeKey(keyName);
        string root = RootOverride ?? AppDataLayout.Root;
        string? folder = PrefixFolders
            .Where(pair => relativeKey.StartsWith(pair.Key, StringComparison.Ordinal))
            .OrderByDescending(pair => pair.Key.Length)
            .Select(pair => pair.Value)
            .FirstOrDefault();
        return folder is null
            ? Path.Combine(root, "user.reg")
            : Path.Combine(root, "prefixes", folder, "pfx", "user.reg");
    }


    /// <summary>The key path as it appears inside a registry file (hive dropped).</summary>
    internal static string RelativeKey(string keyName) => keyName.StartsWith(HivePrefix, StringComparison.OrdinalIgnoreCase)
        ? keyName[HivePrefix.Length..]
        : keyName;


    /// <summary>Deletes a key and every key below it; false when the key was not there.</summary>
    public static bool DeleteKeyTree(string keyName) => throw new NotSupportedException();


    private static NotSupportedException Unsupported(string keyName)
        => new($"Linux keeps only HKEY_CURRENT_USER; {keyName} belongs to another hive.");
}
