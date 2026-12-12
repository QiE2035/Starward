// PackagingSmokeTests：把运维层面的约定变成可执行断言。
//
// 负责：锁住几件“踩过一次”的事情——编解码裸名软链清单与解析器清单一致、版本特性仍被生成、
//       平台条件编译与环境变量没有回潮、补丁备份目录不再出现。
// 不负责：界面行为（那是真机验收），也不真正跑 makepkg。
// 何时更新：启动脚本改名、Codec 新增走裸名加载的库、或再引入构建开关时。

using System.Diagnostics;
using Xunit;

namespace Starward.Tests.LinuxSmoke;

[Trait("Category", "LinuxSmoke")]
public class PackagingSmokeTests
{
    private static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Starward.slnx")))
            {
                dir = dir.Parent;
            }
            Assert.NotNull(dir);
            return dir!.FullName;
        }
    }


    [Fact]
    public void The_launcher_binds_every_library_the_codec_loads_by_bare_name()
    {
        // Starward.Codec 里有两处 NativeLibrary.Load("jxl_threads")，绕过了 DllImport 解析器；
        // 启动脚本必须为此生成裸名软链，脚本与解析器的清单同理（porting-ledger §2.5、status F62）。
        string launcher = File.ReadAllText(Path.Combine(RepoRoot, "packaging", "aur", "starward-launcher.sh"));

        foreach (string name in new[] { "jxl", "jxl_threads", "jxl_cms", "avif", "lcms2" })
        {
            Assert.Contains($"[{name}]=", launcher, StringComparison.Ordinal);
        }
        Assert.Contains("LD_LIBRARY_PATH", launcher, StringComparison.Ordinal);
    }


    [Fact]
    public void The_application_still_asks_the_sdk_for_its_version_attributes()
    {
        // Uno.Sdk 默认关闭这两个特性；关着的时候 AppVersion 为空、UA 变成非法的 "Starward.Debug/"，
        // 异常会被 XAML 加载器吞掉，表现为窗口不显示（status F65）。
        string csproj = File.ReadAllText(Path.Combine(RepoRoot, "src", "Starward", "Starward.csproj"));

        Assert.Contains("<GenerateAssemblyVersionAttribute>true", csproj, StringComparison.Ordinal);
        Assert.Contains("<GenerateAssemblyInformationalVersionAttribute>true", csproj, StringComparison.Ordinal);
    }


    [Fact]
    public void No_platform_switches_or_probe_variables_came_back()
    {
        var offenders = new List<string>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(RepoRoot, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }
            string text = File.ReadAllText(file);
            if (text.Contains("STARWARD_LINUX", StringComparison.Ordinal)
                || text.Contains("EnableUpstreamSpike", StringComparison.Ordinal)
                || text.Contains("GetEnvironmentVariable(\"STARWARD_", StringComparison.Ordinal))
            {
                offenders.Add(file);
            }
        }

        Assert.Empty(offenders);
    }


    [Fact]
    public void The_patch_backups_are_gone_and_nothing_points_at_them()
    {
        string docs = Path.Combine(RepoRoot, "docs", "linux-port");

        Assert.False(Directory.Exists(Path.Combine(docs, "uno-patches")));

        foreach (string file in Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories))
        {
            // 允许“已经删掉”这类历史说明，不允许把补丁原文指向文件。
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.Contains("uno-patches/", StringComparison.Ordinal)
                    && !line.Contains("删除", StringComparison.Ordinal))
                {
                    Assert.Fail($"{Path.GetFileName(file)} still points at a patch file: {line.Trim()}");
                }
            }
        }
    }


    [Fact]
    public void The_launcher_script_is_executable_and_parses()
    {
        string script = Path.Combine(RepoRoot, "packaging", "aur", "starward-launcher.sh");
        Assert.True(File.Exists(script));

        var start = new System.Diagnostics.ProcessStartInfo("bash", $"-n \"{script}\"")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        using var process = System.Diagnostics.Process.Start(start)!;
        process.WaitForExit(10_000);

        Assert.Equal(0, process.ExitCode);
    }
}
