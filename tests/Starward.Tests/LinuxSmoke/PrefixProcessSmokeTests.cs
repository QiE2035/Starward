using System;
using System.IO;
using System.Linq;
using Starward.Linux.Games;
using Starward.Linux.Runtime;
using Xunit;
using Xunit.Abstractions;

namespace Starward.Tests.LinuxSmoke;

/// <summary>
/// Runs the prefix scan against the real <c>/proc</c> of this machine: proves the parser survives real
/// <c>environ</c> files (binary, NUL separated, permission denied for foreign users) and that a prefix nobody
/// uses reports zero processes. Category=LinuxSmoke: the assertion is trivial, the log line is the evidence.
/// </summary>
[Trait("Category", "LinuxSmoke")]
public class PrefixProcessSmokeTests
{
    private readonly ITestOutputHelper _output;

    public PrefixProcessSmokeTests(ITestOutputHelper output) => _output = output;


    [Fact]
    public void Scanning_the_real_proc_finds_nothing_for_an_unused_prefix()
    {
        int visible = Directory.EnumerateDirectories("/proc")
            .Count(path => int.TryParse(Path.GetFileName(path), out _));

        var found = PrefixProcesses.Find("/tmp/starward-no-such-prefix/pfx", new ProcFsProcessSource());

        _output.WriteLine($"/proc entries      : {visible}");
        _output.WriteLine($"prefixes resolved  : 0 (looked for /tmp/starward-no-such-prefix/pfx)");
        _output.WriteLine($"processes found    : {found.Count}");

        Assert.Empty(found);
        Assert.True(visible > 1);
    }
}
