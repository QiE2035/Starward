using System;
using System.Collections.Generic;

namespace Starward.Linux.Registry;

/// <summary>
/// The <c>Microsoft.Win32.RegistryKey</c> view over a registry file: the members the upstream call sites use.
/// </summary>
/// <remarks>
/// Values are read on every access because the game rewrites its <c>user.reg</c> while it runs.
/// No caching, no handle lifetime: <see cref="Dispose"/> exists only so <c>using</c> stays valid.
/// </remarks>
public sealed class LinuxRegistryKey : IDisposable
{
    private readonly string _keyName;

    /// <summary>The <c>HKEY_CURRENT_USER</c> root view, which only forwards to its subkeys.</summary>
    internal LinuxRegistryKey(string keyName) => _keyName = keyName;


    /// <summary>Opens a subkey for reading, or null when the hive or the key does not exist.</summary>
    public LinuxRegistryKey? OpenSubKey(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        string full = Combine(name);
        if (LinuxRegistry.ResolvePath(full) is not { } path || !System.IO.File.Exists(path))
        {
            return null;
        }
        var file = WineRegistryFile.Load(path);
        return file.FindSection(LinuxRegistry.RelativeKey(full)) is null ? null : new LinuxRegistryKey(full);
    }


    /// <summary>Creates a subkey, so that later writes to it land in an existing section.</summary>
    public LinuxRegistryKey CreateSubKey(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return LinuxRegistry.CreateSubKey(Combine(name));
    }


    /// <summary>The value, or null when it is not set.</summary>
    public object? GetValue(string? name) => name is null ? null : LinuxRegistry.GetValue(_keyName, name, null);


    /// <summary>The value, or <paramref name="defaultValue"/> when it is not set.</summary>
    public object? GetValue(string? name, object? defaultValue)
        => name is null ? defaultValue : LinuxRegistry.GetValue(_keyName, name, defaultValue);


    /// <summary>Every value name in this key.</summary>
    public string[] GetValueNames()
    {
        if (Section() is not { } section)
        {
            return Array.Empty<string>();
        }
        var names = new List<string>(section.Values.Count);
        foreach (var value in section.Values)
        {
            names.Add(value.Name);
        }
        return names.ToArray();
    }


    /// <summary>Writes a value into this key.</summary>
    public void SetValue(string? name, object value) => LinuxRegistry.SetValue(_keyName, name, value);


    /// <summary>Writes a value with an explicit kind; the kind follows the value's type on Linux.</summary>
    public void SetValue(string? name, object value, Microsoft.Win32.RegistryValueKind valueKind)
        => LinuxRegistry.SetValue(_keyName, name, value);


    /// <summary>Removes a value; false when it was not there.</summary>
    public bool DeleteValue(string? name) => DeleteValue(name, false);


    /// <summary>Removes a value, optionally complaining when it is missing.</summary>
    public bool DeleteValue(string? name, bool throwOnMissingValue)
    {
        bool removed = DeleteValueCore(name);
        if (!removed && throwOnMissingValue && name is not null)
        {
            throw new System.IO.FileNotFoundException($"The registry value {name} does not exist.");
        }
        return removed;
    }


    /// <summary>Removes a subkey and everything below it; false when it was not there.</summary>
    public bool DeleteSubKeyTree(string name, bool throwOnMissingSubKey = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        string full = Combine(name);
        if (LinuxRegistry.ResolvePath(full) is not { } path || !System.IO.File.Exists(path))
        {
            if (throwOnMissingSubKey)
            {
                throw new System.IO.FileNotFoundException($"The registry key {name} does not exist.");
            }
            return false;
        }
        return WineRegistryFile.Load(path).RemoveSectionTree(LinuxRegistry.RelativeKey(full), path);
    }


    private bool DeleteValueCore(string? name)
    {
        if (name is null || LinuxRegistry.ResolvePath(_keyName) is not { } path || !System.IO.File.Exists(path))
        {
            return false;
        }
        var file = WineRegistryFile.Load(path);
        if (!file.DeleteValue(LinuxRegistry.RelativeKey(_keyName), name))
        {
            return false;
        }
        file.Save(path);
        return true;
    }


    /// <summary>The immediate child key names, as stored in the file.</summary>
    public string[] GetSubKeyNames()
    {
        if (LinuxRegistry.ResolvePath(_keyName) is not { } path || !System.IO.File.Exists(path))
        {
            return Array.Empty<string>();
        }
        string prefix = LinuxRegistry.RelativeKey(_keyName) + @"\";
        var names = new List<string>();
        foreach (var section in WineRegistryFile.Load(path).Sections)
        {
            if (!section.Key.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }
            string rest = section.Key[prefix.Length..];
            int separator = rest.IndexOf('\\');
            string child = separator < 0 ? rest : rest[..separator];
            if (child.Length > 0 && !names.Contains(child))
            {
                names.Add(child);
            }
        }
        return names.ToArray();
    }


    public void Dispose() { }


    private WineRegistrySection? Section()
    {
        if (LinuxRegistry.ResolvePath(_keyName) is not { } path || !System.IO.File.Exists(path))
        {
            return null;
        }
        return WineRegistryFile.Load(path).FindSection(LinuxRegistry.RelativeKey(_keyName));
    }


    private string Combine(string name)
        => _keyName.EndsWith('\\') ? _keyName + name : _keyName + @"\" + name;
}
