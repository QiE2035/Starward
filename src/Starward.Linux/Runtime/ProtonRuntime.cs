namespace Starward.Linux.Runtime;

/// <summary>Which launcher family a discovered runtime belongs to.</summary>
public enum RunnerKind
{
    /// <summary>A Proton build with <c>proton</c> and <c>files/</c>.</summary>
    Proton,

    /// <summary>A system Wine binary started against the prefix directly.</summary>
    Wine,

    /// <summary>The umu-run launcher, used as a last-resort Proton wrapper.</summary>
    Umu,

    /// <summary>A user-configured executable or script used as an argv prefix.</summary>
    Custom,
}

/// <summary>
/// One Proton installation found on disk. <see cref="Version"/> comes from the
/// <c>version</c> file inside the directory and is what a prefix records, so that a
/// runtime upgrade can be detected later.
/// </summary>
public sealed record ProtonRuntime(
    string Id,
    string DisplayName,
    string Version,
    string RootDirectory,
    string ProtonScriptPath,
    string FilesDirectory,
    RunnerKind Kind = RunnerKind.Proton,
    IReadOnlyList<string>? CustomArguments = null,
    bool IsManaged = false)
{
    /// <summary>Proton needs <c>proton</c> + <c>files/</c>; fallback runners only need an executable.</summary>
    public bool IsUsable => Kind == RunnerKind.Proton
        ? File.Exists(ProtonScriptPath) && Directory.Exists(FilesDirectory)
        : Path.IsPathFullyQualified(ProtonScriptPath) && File.Exists(ProtonScriptPath);

    /// <summary>Path of the bundled <c>wine</c> binary, used for registry read-back verification.</summary>
    public string WineBinaryPath => Path.Combine(FilesDirectory, "bin", "wine");

    public bool IsFallback => Kind != RunnerKind.Proton;
}
