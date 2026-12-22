namespace Starward.Linux.Runtime;

/// <summary>A terminal emulator resolved from <c>PATH</c>, plus the flag that precedes its command.</summary>
public sealed record TerminalCommand(string Executable, string ExecuteFlag, string? ResolvedPath = null);

/// <summary>
/// Builds the argv that opens an interactive shell inside a game's prefix environment.
/// </summary>
/// <remarks>
/// This is the "debug shell" button: the user asked for a terminal, so spawning one is the
/// feature itself. The environment comes from the same <see cref="ProtonLaunchPlan"/> used for
/// the game, so <c>winecfg</c>, <c>wine reg query</c> and friends see the right prefix.
/// </remarks>
public static class DebugShell
{
    /// <summary>Ordered by preference; the first one present on <c>PATH</c> wins.</summary>
    public static IReadOnlyList<TerminalCommand> KnownTerminals { get; } =
    [
        new("konsole", "-e"),
        new("gnome-terminal", "--"),
        new("kgx", "--"),
        new("alacritty", "-e"),
        new("kitty", ""),
        new("foot", ""),
        new("xterm", "-e"),
    ];

    /// <summary>Resolve the terminal to use, or null when none of the known ones exist.</summary>
    public static TerminalCommand? Resolve(string? pathVariable = null, string separator = ":")
    {
        var path = pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        var directories = path.Split(separator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var terminal in KnownTerminals)
        {
            foreach (var directory in directories)
            {
                if (File.Exists(Path.Combine(directory, terminal.Executable)))
                {
                    return terminal with { ResolvedPath = Path.GetFullPath(Path.Combine(directory, terminal.Executable)) };
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Argument vector: terminal flag, <c>env</c>, the plan's variables, then an interactive shell
    /// in the working directory. <c>env</c> keeps the values out of a shell string, so nothing is
    /// re-quoted or interpreted.
    /// </summary>
    public static IReadOnlyList<string> BuildArguments(
        TerminalCommand terminal,
        ProtonLaunchPlan plan,
        string? shell = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(plan);

        var arguments = new List<string>();
        if (!string.IsNullOrEmpty(terminal.ExecuteFlag))
        {
            arguments.Add(terminal.ExecuteFlag);
        }

        arguments.Add("env");
        // GNU env only accepts options before NAME=VALUE pairs: `env NAME=VALUE -u X`
        // treats "-u" as the command name. Keep every unset option first.
        foreach (var name in plan.EnvironmentToUnset.Order(StringComparer.Ordinal))
        {
            arguments.Add("-u");
            arguments.Add(name);
        }

        foreach (var pair in plan.Environment.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            arguments.Add($"{pair.Key}={pair.Value}");
        }

        arguments.Add(shell ?? "/bin/bash");
        return arguments;
    }

    /// <summary>Same plan, as a copy-pasteable line for the diagnostics panel.</summary>
    public static string Describe(TerminalCommand terminal, ProtonLaunchPlan plan, string? shell = null)
    {
        var parts = new List<string> { terminal.Executable };
        parts.AddRange(BuildArguments(terminal, plan, shell).Select(Quote));
        return "cd " + Quote(plan.WorkingDirectory) + " && " + string.Join(' ', parts);
    }

    private static string Quote(string value) =>
        value.Any(char.IsWhiteSpace) || value.Contains('\'') ? "'" + value.Replace("'", "'\"'\"'") + "'" : value;
}
