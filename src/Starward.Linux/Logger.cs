using System;
using System.IO;

namespace Starward.Linux;

/// <summary>
/// Minimal process-wide logger: console plus a single rolling file, no external dependency.
/// </summary>
/// <remarks>
/// The Windows build uses Serilog with a full sink set. Everything the Linux port logs is
/// diagnostics, so a file that the user can attach to a bug report is enough; the format is
/// stable and line based so it can be grepped.
/// </remarks>
public static class Logger
{
    private static readonly Lock Gate = new();

    private static string? _filePath;

    /// <summary>
    /// Turn file logging on. Called once at startup with the XDG data directory; before that
    /// (and if the directory is not writable) messages only reach the console.
    /// </summary>
    public static void Initialize(string directory, string fileName = "starward.log")
    {
        try
        {
            Directory.CreateDirectory(directory);
            _filePath = Path.Combine(directory, fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _filePath = null;
        }
    }

    public static void Debug(string message) => Write("DBG", message);

    public static void Info(string message) => Write("INF", message);

    public static void Warn(string message) => Write("WRN", message);

    public static void Error(string message) => Write("ERR", message);

    public static void Error(Exception ex, string message) => Write("ERR", $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}";

        lock (Gate)
        {
            Console.Error.WriteLine(line);
            if (_filePath is null)
            {
                return;
            }

            try
            {
                File.AppendAllText(_filePath, line + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Losing log lines must never break the app.
                _filePath = null;
            }
        }
    }
}
