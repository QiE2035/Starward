namespace Starward.Linux.Runtime;

/// <summary>Everything needed to start one game through a Proton runtime.</summary>
public sealed record ProtonLaunchRequest(
    ProtonRuntime Runtime,
    string PrefixRoot,
    string ClientInstallPath,
    string InstallDirectory,
    string ExecutablePath,
    IReadOnlyList<string>? Arguments = null,
    string? SteamAppId = null,
    bool EnableMangoHud = false,
    string? MangoHudConfig = null,
    string? ProtonFixesAppId = null,
    bool EnableProtonLog = false,
    string? UmuProtonPath = null,
    string? WineDllOverrides = null);

/// <summary>
/// A ready-to-execute plan: the argv for <c>proton</c>, the environment to add, and the
/// variables to strip from the inherited environment.
/// </summary>
public sealed record ProtonLaunchPlan(
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Environment,
    IReadOnlyCollection<string> EnvironmentToUnset,
    string WorkingDirectory,
    string PrefixRoot)
{
    /// <summary>Wine prefix directory Proton creates inside <see cref="PrefixRoot"/>.</summary>
    public string WinePrefix => Path.Combine(PrefixRoot, "pfx");
}

/// <summary>
/// Builds the launch plan for <c>proton waitforexitandrun</c>.
///
/// Design notes (see docs/linux-port/runtime.md "现行实测事实" F1/F8/F9):
/// <list type="bullet">
/// <item>Only four <c>STEAM_COMPAT_*</c> variables are required; no Steam client is involved.</item>
/// <item><c>UMU_ID</c> is never set implicitly: without it Proton uses its own
/// <c>steam.exe</c> as the parent process, which is exactly what the anti-cheat expects.</item>
/// <item>MangoHud is a host-side Vulkan layer, so only <c>MANGOHUD</c> is forwarded, and only on request.</item>
/// </list>
/// </summary>
public sealed class ProtonSession
{
    /// <summary>Variables that must not leak from the parent environment into the game.</summary>
    public static readonly IReadOnlyCollection<string> AlwaysUnset =
    [
        "UMU_ID",
        "UMU_USE_STEAM",
        "STEAM_COMPAT_APP_ID",
        "MANGOHUD",
        "MANGOHUD_CONFIG",
        "PROTON_LOG",
        "PROTON_LOG_DIR",
        "PROTONPATH",
        "GAMEID",
        "WINEPREFIX",
        "WINEDLLOVERRIDES",
    ];

    public ProtonLaunchPlan Build(ProtonLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Runtime);

        if (!request.Runtime.IsUsable)
        {
            throw new InvalidOperationException($"Proton runtime '{request.Runtime.Id}' is not usable: {request.Runtime.RootDirectory}");
        }

        RequireAbsoluteExistingDirectory(request.PrefixRoot, nameof(request.PrefixRoot));
        RequireAbsoluteExistingDirectory(request.ClientInstallPath, nameof(request.ClientInstallPath));
        RequireAbsoluteExistingDirectory(request.InstallDirectory, nameof(request.InstallDirectory));

        if (!Path.IsPathFullyQualified(request.ExecutablePath) || !File.Exists(request.ExecutablePath))
        {
            throw new FileNotFoundException($"Game executable was not found: {request.ExecutablePath}", request.ExecutablePath);
        }

        var unset = new HashSet<string>(AlwaysUnset, StringComparer.Ordinal);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal);
        RunnerKind kind = request.Runtime.Kind;

        if (kind == RunnerKind.Proton)
        {
            environment["STEAM_COMPAT_DATA_PATH"] = request.PrefixRoot;
            environment["STEAM_COMPAT_CLIENT_INSTALL_PATH"] = request.ClientInstallPath;
            environment["STEAM_COMPAT_INSTALL_PATH"] = request.InstallDirectory;
        }
        else
        {
            unset.Add("STEAM_COMPAT_DATA_PATH");
            unset.Add("STEAM_COMPAT_CLIENT_INSTALL_PATH");
            unset.Add("STEAM_COMPAT_INSTALL_PATH");
            environment["WINEPREFIX"] = Path.Combine(request.PrefixRoot, "pfx");
            environment["STARWARD_WINE_PREFIX"] = request.PrefixRoot;
            unset.Remove("WINEPREFIX");
            if (kind == RunnerKind.Umu)
            {
                environment["GAMEID"] = "starward";
                unset.Remove("GAMEID");
                if (!string.IsNullOrWhiteSpace(request.UmuProtonPath))
                {
                    environment["PROTONPATH"] = request.UmuProtonPath;
                    unset.Remove("PROTONPATH");
                }
            }
            if (!string.IsNullOrWhiteSpace(request.WineDllOverrides))
            {
                environment["WINEDLLOVERRIDES"] = request.WineDllOverrides;
                unset.Remove("WINEDLLOVERRIDES");
            }
        }

        if (kind == RunnerKind.Proton && !string.IsNullOrWhiteSpace(request.SteamAppId))
        {
            environment["STEAM_COMPAT_APP_ID"] = request.SteamAppId;
        }

        if (kind == RunnerKind.Proton && !string.IsNullOrWhiteSpace(request.ProtonFixesAppId))
        {
            // Explicit opt-in only, and never combined with UMU_USE_STEAM so Proton keeps using steam.exe.
            environment["UMU_ID"] = request.ProtonFixesAppId;
            unset.Remove("UMU_ID");
        }

        if (request.EnableMangoHud)
        {
            environment["MANGOHUD"] = "1";
            unset.Remove("MANGOHUD");
            if (!string.IsNullOrWhiteSpace(request.MangoHudConfig))
            {
                environment["MANGOHUD_CONFIG"] = request.MangoHudConfig;
                unset.Remove("MANGOHUD_CONFIG");
            }
        }

        if (kind == RunnerKind.Proton && request.EnableProtonLog)
        {
            environment["PROTON_LOG"] = "1";
            environment["PROTON_LOG_DIR"] = Path.Combine(request.PrefixRoot, "logs");
            unset.Remove("PROTON_LOG");
            unset.Remove("PROTON_LOG_DIR");
        }

        var arguments = new List<string>();
        switch (kind)
        {
            case RunnerKind.Proton:
                arguments.Add("waitforexitandrun");
                arguments.Add(request.ExecutablePath);
                if (request.Arguments is not null)
                {
                    arguments.AddRange(request.Arguments);
                }
                break;
            case RunnerKind.Custom:
                if (request.Runtime.CustomArguments is not null)
                {
                    arguments.AddRange(request.Runtime.CustomArguments);
                }
                arguments.Add(request.ExecutablePath);
                if (request.Arguments is not null)
                {
                    arguments.AddRange(request.Arguments);
                }
                break;
            default:
                arguments.Add(request.ExecutablePath);
                if (request.Arguments is not null)
                {
                    arguments.AddRange(request.Arguments);
                }
                break;
        }

        return new ProtonLaunchPlan(arguments, environment, unset.ToArray(), request.InstallDirectory, request.PrefixRoot);
    }

    private static void RequireAbsoluteExistingDirectory(string path, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("The path must be absolute.", parameterName);
        }

        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException($"Directory was not found: {path}");
        }
    }
}
