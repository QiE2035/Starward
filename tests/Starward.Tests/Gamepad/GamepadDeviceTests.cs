using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Starward.Linux.Gamepad;
using Xunit;

namespace Starward.Tests.Gamepad;

/// <summary>
/// Discovery and event decoding against a real device node. The device is a virtual gamepad this test creates
/// through <c>/dev/uinput</c> (the fixture script is <c>tools/virtual-gamepad.py</c>), so nothing here needs
/// hardware — but it does need the kernel to allow uinput, hence the gate.
/// </summary>
public class GamepadDeviceTests
{
    private const string DeviceName = "Starward Virtual Pad";


    [Fact]
    public void A_virtual_gamepad_is_discovered_and_its_button_events_decode()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_GAMEPAD") != "1")
        {
            return;
        }

        string script = Path.Combine(RepoRoot(), "tools", "virtual-gamepad.py");
        Assert.True(File.Exists(script), $"missing fixture script {script}");

        using var fixture = StartFixture(script);
        // uinput registration and the udev event-node appear a moment after the process starts.
        InputDevice? device = WaitForDevice(TimeSpan.FromSeconds(10));
        Assert.NotNull(device);
        Assert.Contains("Starward", device.Name);

        var events = ReadFor(device.EventNode!, TimeSpan.FromSeconds(6));
        Assert.Contains(events, x => x.Type == InputEventType.Key && x.Code == 0x130 && x.Value == 1);
    }


    /// <summary>The repo root, found by walking up until the fixture script's directory exists.</summary>
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }


    private static System.Diagnostics.Process StartFixture(string script)
    {
        var info = new System.Diagnostics.ProcessStartInfo("uv")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add("run");
        info.ArgumentList.Add("--quiet");
        info.ArgumentList.Add("--with");
        info.ArgumentList.Add("evdev");
        info.ArgumentList.Add("python");
        info.ArgumentList.Add(script);
        info.ArgumentList.Add("--name");
        info.ArgumentList.Add(DeviceName);
        return System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException("could not start uv");
    }


    private static InputDevice? WaitForDevice(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var device = InputDevices.Gamepads()
                .FirstOrDefault(x => x.Name.Contains("Starward", StringComparison.OrdinalIgnoreCase) && x.EventNode is not null);
            if (device is not null)
            {
                return device;
            }

            Thread.Sleep(200);
        }

        return null;
    }


    /// <summary>Reads the raw node the way the host does: blocking reads of whole <c>input_event</c> records.</summary>
    private static System.Collections.Generic.List<InputEvent> ReadFor(string node, TimeSpan window)
    {
        var events = new System.Collections.Generic.List<InputEvent>();
        int fd = Libc.open(node, 0);
        Assert.True(fd >= 0, $"open {node} failed");
        try
        {
            var deadline = DateTime.UtcNow + window;
            var buffer = new byte[InputEventReader.Size * 64];
            while (DateTime.UtcNow < deadline)
            {
                nint read = Libc.read(fd, buffer, buffer.Length);
                if (read <= 0)
                {
                    Thread.Sleep(20);
                    continue;
                }

                events.AddRange(InputEventReader.ReadAll(buffer.AsSpan(0, (int)read)));
            }
        }
        finally
        {
            Libc.close(fd);
        }

        return events;
    }
}
