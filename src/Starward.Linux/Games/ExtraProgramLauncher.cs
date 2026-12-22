using Starward.Linux.Process;
using Starward.Linux.Runtime;

namespace Starward.Linux.Games;

/// <summary>
/// Starts one configured helper program, optionally with the same Proton environment as the
/// game. Used both after the game process is observed and by the manual "start now" button.
/// </summary>
public static class ExtraProgramLauncher
{
    public static System.Diagnostics.Process Start(
        ExtraProgram program,
        ProtonLaunchPlan plan,
        string installDirectory)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);

        if (string.IsNullOrWhiteSpace(program.Path) || !Path.IsPathFullyQualified(program.Path))
        {
            throw new ArgumentException($"附加程序“{program.Name}”的可执行文件必须是绝对路径。", nameof(program));
        }

        var executable = Path.GetFullPath(program.Path);
        if (!File.Exists(executable))
        {
            throw new FileNotFoundException($"未找到附加程序“{program.Name}”：{executable}", executable);
        }

        var workingDirectory = string.IsNullOrWhiteSpace(program.WorkingDirectory)
            ? installDirectory
            : program.WorkingDirectory;
        if (!Path.IsPathFullyQualified(workingDirectory))
        {
            throw new ArgumentException($"附加程序“{program.Name}”的工作目录必须是绝对路径。", nameof(program));
        }

        if (!Directory.Exists(workingDirectory))
        {
            throw new DirectoryNotFoundException($"附加程序“{program.Name}”的工作目录不存在：{workingDirectory}");
        }

        var policy = new RuntimeExecutablePolicy(allowedExecutables: [executable]);
        var runner = new ProcessRunner(policy);
        var request = new ProcessRequest(
            new ExecutableSpec(executable, program.Name),
            program.Arguments,
            workingDirectory,
            program.InheritGameEnvironment ? plan.Environment : null,
            EnvironmentToRemove: program.InheritGameEnvironment ? plan.EnvironmentToUnset : null);
        return runner.Start(request);
    }
}
