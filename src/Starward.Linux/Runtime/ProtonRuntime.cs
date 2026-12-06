namespace Starward.Linux.Runtime;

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
    string FilesDirectory)
{
    /// <summary>The layout Proton itself requires: the <c>proton</c> script plus <c>files/</c>.</summary>
    public bool IsUsable => File.Exists(ProtonScriptPath) && Directory.Exists(FilesDirectory);

    /// <summary>Path of the bundled <c>wine</c> binary, used for registry read-back verification.</summary>
    public string WineBinaryPath => Path.Combine(FilesDirectory, "bin", "wine");
}
