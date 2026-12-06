using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.Interop;

/// <summary>What a <c>starward://</c> URI asks the app to do.</summary>
public enum UrlCommand
{
    Unknown,
    StartGame,
    PlayTime,
}

/// <summary>A parsed protocol URL: the action, the game and its query parameters.</summary>
public sealed record UrlRequest(UrlCommand Command, GameBiz? GameBiz, IReadOnlyDictionary<string, string> Parameters)
{
    public string? InstallPath => Parameters.TryGetValue("install_path", out var value) ? value : null;

    public int? Pid => Parameters.TryGetValue("pid", out var value) && int.TryParse(value, out var pid) ? pid : null;
}

/// <summary>
/// Parses the <c>starward://</c> URLs that the Windows launcher hands to the app, mirroring
/// <c>Starward/Features/UrlProtocol/UrlProtocolService.HandleUrlProtocolAsync</c>.
/// </summary>
/// <remarks>
/// The URL shape is <c>starward://&lt;command&gt;/&lt;game_biz&gt;?key=value</c>. Parsing is kept free
/// of any UI or process dependency so it can be tested directly.
/// </remarks>
public static class UrlProtocolParser
{
    public const string Scheme = "starward";
    public const string HypLoginScheme = "starward-hyp-login";

    public static UrlRequest Parse(string? url)
    {
        var empty = new UrlRequest(UrlCommand.Unknown, null, new Dictionary<string, string>());
        if (string.IsNullOrWhiteSpace(url))
        {
            return empty;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return empty;
        }

        if (uri.Scheme is not (Scheme or HypLoginScheme))
        {
            return empty;
        }

        var command = uri.Host.ToLowerInvariant() switch
        {
            "startgame" => UrlCommand.StartGame,
            "playtime" => UrlCommand.PlayTime,
            _ => UrlCommand.Unknown,
        };

        var parameters = ParseQuery(uri.Query);
        GameBiz? biz = null;
        var path = uri.AbsolutePath.Trim('/');
        if (path.Length > 0 && GameBiz.TryParse(Uri.UnescapeDataString(path), out var parsed))
        {
            biz = parsed;
        }

        return new UrlRequest(command, biz, parameters);
    }

    /// <summary>
    /// <c>?a=1&amp;b=2</c> to a dictionary. Repeated keys keep the first value, matching
    /// <c>HttpUtility.ParseQueryString</c> usage upstream where only single values are read.
    /// </summary>
    internal static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(query))
        {
            return result;
        }

        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            string key = eq < 0 ? pair : pair[..eq];
            string value = eq < 0 ? "" : pair[(eq + 1)..];
            key = Uri.UnescapeDataString(key);
            if (!result.ContainsKey(key))
            {
                result[key] = Uri.UnescapeDataString(value);
            }
        }

        return result;
    }
}

/// <summary>
/// Registers <c>starward://</c> as a URI scheme handler through the freedesktop files.
/// </summary>
/// <remarks>
/// A <c>.desktop</c> entry with <c>MimeType=x-scheme-handler/…</c> plus a
/// <c>[Default Applications]</c> line in <c>mimeapps.list</c> is the specification. Writing those
/// two files directly is the contract-level way to do it; <c>xdg-mime</c> is a helper over the same
/// files and would only add a process to spawn.
/// </remarks>
public sealed class UrlSchemeRegistration
{
    public const string DesktopFileName = "com.starward.linux.desktop";

    public static readonly string[] Schemes = [UrlProtocolParser.Scheme, UrlProtocolParser.HypLoginScheme];

    private readonly string _applicationsDirectory;
    private readonly string _mimeAppsPath;

    public UrlSchemeRegistration(string dataHome, string configHome)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataHome);
        ArgumentException.ThrowIfNullOrEmpty(configHome);
        _applicationsDirectory = Path.Combine(dataHome, "applications");
        _mimeAppsPath = Path.Combine(configHome, "mimeapps.list");
    }

    public string DesktopFilePath => Path.Combine(_applicationsDirectory, DesktopFileName);

    public string MimeAppsPath => _mimeAppsPath;

    /// <summary>The <c>.desktop</c> body for an executable, with every scheme declared.</summary>
    public static string BuildDesktopEntry(string executablePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        var mimeTypes = string.Join(';', Schemes.Select(s => $"x-scheme-handler/{s}"));
        var quoted = executablePath.Contains(' ') ? $"\"{executablePath}\"" : executablePath;

        var builder = new StringBuilder();
        builder.AppendLine("[Desktop Entry]");
        builder.AppendLine("Type=Application");
        builder.AppendLine("Name=Starward");
        builder.AppendLine("Comment=Game launcher for miHoYo games");
        builder.AppendLine($"Exec={quoted} %u");
        builder.AppendLine("Terminal=false");
        builder.AppendLine("Categories=Game;Utility;");
        builder.AppendLine("StartupWMClass=Starward");
        builder.AppendLine($"MimeType={mimeTypes};");
        return builder.ToString();
    }

    /// <summary>Write the desktop entry and make this app the default handler for its schemes.</summary>
    public void Install(string executablePath)
    {
        Directory.CreateDirectory(_applicationsDirectory);
        File.WriteAllText(DesktopFilePath, BuildDesktopEntry(executablePath));
        File.SetUnixFileMode(DesktopFilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var existing = File.Exists(_mimeAppsPath) ? File.ReadAllText(_mimeAppsPath) : "";
        File.WriteAllText(_mimeAppsPath, MergeMimeApps(existing, DesktopFileName));
    }

    /// <summary>Remove the desktop entry and drop this app from <c>[Default Applications]</c>.</summary>
    public void Uninstall()
    {
        if (File.Exists(DesktopFilePath))
        {
            File.Delete(DesktopFilePath);
        }

        if (File.Exists(_mimeAppsPath))
        {
            File.WriteAllText(_mimeAppsPath, MergeMimeApps(File.ReadAllText(_mimeAppsPath), null));
        }
    }

    /// <summary>
    /// Set (or with <paramref name="handler"/> null, remove) the handler for every scheme, preserving
    /// all unrelated lines and sections of an existing <c>mimeapps.list</c>.
    /// </summary>
    internal static string MergeMimeApps(string? content, string? handler)
    {
        var lines = (content ?? "").Replace("\r\n", "\n").Split('\n').ToList();
        var output = new List<string>(lines.Count + Schemes.Length);
        bool inDefaults = false;
        bool wroteHeader = false;
        var handled = new HashSet<string>(StringComparer.Ordinal);

        void WriteMissingHandlers()
        {
            foreach (var scheme in Schemes)
            {
                string key = $"x-scheme-handler/{scheme}";
                if (!handled.Contains(key) && handler is not null)
                {
                    output.Add($"{key}={handler}");
                }
            }
        }

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (inDefaults)
                {
                    WriteMissingHandlers();
                    inDefaults = false;
                }

                inDefaults = line == "[Default Applications]";
                if (inDefaults)
                {
                    wroteHeader = true;
                }

                output.Add(line);
                continue;
            }

            if (inDefaults)
            {
                int eq = line.IndexOf('=');
                string key = eq < 0 ? "" : line[..eq].Trim();
                if (Schemes.Any(s => key == $"x-scheme-handler/{s}"))
                {
                    // Replace or drop the line this app owns.
                    if (handler is not null)
                    {
                        output.Add($"{key}={handler}");
                    }

                    handled.Add(key);
                    continue;
                }
            }

            output.Add(line);
        }

        if (inDefaults)
        {
            WriteMissingHandlers();
        }

        if (!wroteHeader && handler is not null)
        {
            if (output.Count > 0 && output[^1].Length > 0)
            {
                output.Add("");
            }

            output.Add("[Default Applications]");
            WriteMissingHandlers();
        }

        // Collapse trailing blank lines to exactly one newline at end of file.
        while (output.Count > 0 && output[^1].Length == 0)
        {
            output.RemoveAt(output.Count - 1);
        }

        return output.Count == 0 ? "" : string.Join('\n', output) + "\n";
    }
}
