namespace Starward.Linux.Runtime;

/// <summary>
/// Extracts .tar/.tar.gz/.tar.xz/.tar.zst archives through GNU tar after validating entry names.
/// Rejects absolute paths, traversal segments and symlink/hardlink entries.
/// </summary>
internal static class ArchiveExtractor
{
    public static void Extract(string archivePath, string destination)
    {
        if (!File.Exists(archivePath))
        {
            throw new FileNotFoundException("归档文件不存在。", archivePath);
        }
        Directory.CreateDirectory(destination);
        string compression = CompressionFlag(archivePath);
        var names = new List<string>();
        RunTar([compression, "-tf", archivePath], line =>
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }
            ValidateEntry(line, archivePath);
            names.Add(line);
        });
        if (names.Count == 0)
        {
            throw new InvalidDataException("归档为空。");
        }
        RunTar([compression, "-tvf", archivePath], line =>
        {
            if (line.Length > 0 && line[0] is 'l' or 'h')
            {
                throw new InvalidDataException("归档包含符号链接或硬链接，已拒绝解压。");
            }
        });
        RunTar([compression, "-xf", archivePath, "-C", destination, "--no-same-owner", "--no-same-permissions"], null);
    }

    private static void ValidateEntry(string name, string archivePath)
    {
        if (name.StartsWith('/') || name.Contains('\0'))
        {
            throw new InvalidDataException($"归档条目路径不合法：{name}");
        }
        string normalized = name.Replace('\\', '/');
        foreach (var segment in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == "..")
            {
                throw new InvalidDataException($"归档包含路径穿越条目：{name}");
            }
        }
    }

    private static string CompressionFlag(string archivePath)
    {
        if (archivePath.EndsWith(".tar.zst", StringComparison.OrdinalIgnoreCase))
        {
            return "--zstd";
        }
        if (archivePath.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || archivePath.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
        {
            return "-z";
        }
        if (archivePath.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase)
            || archivePath.EndsWith(".txz", StringComparison.OrdinalIgnoreCase))
        {
            return "-J";
        }
        if (archivePath.EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
        {
            return "-";
        }
        throw new InvalidDataException($"不支持的归档格式：{Path.GetFileName(archivePath)}");
    }

    private static void RunTar(string[] arguments, Action<string>? onStdoutLine)
    {
        var info = new System.Diagnostics.ProcessStartInfo("tar")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            if (argument != "-")
            {
                info.ArgumentList.Add(argument);
            }
        }
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException("无法启动 tar。");
        var stdout = process.StandardOutput;
        var stderrTask = process.StandardError.ReadToEndAsync();
        while (stdout.ReadLine() is { } line)
        {
            onStdoutLine?.Invoke(line);
        }
        if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException("解压归档超时。");
        }
        string error = stderrTask.GetAwaiter().GetResult().Trim();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"tar 解压失败（{process.ExitCode}）：{error}");
        }
    }
}
