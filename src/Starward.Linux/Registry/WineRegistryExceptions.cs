// The two failures the registry layer must report instead of guessing.
//
// Responsible for: typed exceptions with a message a page can show unchanged.
// Not responsible for: deciding when they are thrown (LinuxRegistry / WinePrefixLayout do that).
// Update when: a caller needs to branch on the reason rather than show the text.

using System;

namespace Starward.Linux.Registry;

/// <summary>
/// A game registry key has no prefix mapping. Falling back to the application hive would write the
/// value where the game never looks, so the write is refused instead.
/// </summary>
public sealed class RegistryKeyNotMappedException : NotSupportedException
{
    public RegistryKeyNotMappedException(string keyName)
        : base($"""
            注册表键 {keyName} 没有对应的游戏前缀映射，写入应用自己的 hive 不会生效。
            已映射的游戏键见 GameRegistryKeys（Starward.Core/GameRegistry.cs 里的 GamePath_*）。
            """)
    {
        KeyName = keyName;
    }

    /// <summary>The key that has no mapping.</summary>
    public string KeyName { get; }
}


/// <summary>
/// The prefix is missing or was never initialised by Proton, so writing would create a bare
/// <c>pfx/user.reg</c> that Proton later refuses to build on.
/// </summary>
public sealed class WinePrefixNotInitializedException : InvalidOperationException
{
    public WinePrefixNotInitializedException(string prefixDirectory, string operation)
        : base($"""
            Wine 前缀 {prefixDirectory} 还没有被 Proton 初始化（缺 system.reg 和 drive_c），{operation} 会造出一个半成品前缀。
            先启动一次游戏让 Proton 建好前缀，再改这项设置。
            """)
    {
        PrefixDirectory = prefixDirectory;
        Operation = operation;
    }

    /// <summary>The prefix directory that is not usable yet.</summary>
    public string PrefixDirectory { get; }

    /// <summary>What was about to be done, so the message says what was skipped.</summary>
    public string Operation { get; }
}
