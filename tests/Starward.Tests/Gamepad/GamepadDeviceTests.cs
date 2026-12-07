using System;
using System.Threading.Tasks;
using Starward.Linux.Gamepad;
using Xunit;

namespace Starward.Tests.Gamepad;

/// <summary>
/// SDL is the dependency now, so the discovery path is checked through SDL itself: a virtual pad created by
/// <c>tools/virtual-gamepad.py</c> must show up as a game controller.
/// </summary>
public class GamepadDeviceTests
{
    [Fact]
    public async Task Sdl_reports_a_virtual_gamepad_as_a_controller()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_GAMEPAD") != "1")
        {
            return;
        }

        SdlGamepad? pad = null;
        for (int i = 0; i < 60 && pad is null; i++)
        {
            pad = SdlGamepads.Default();
            if (pad is null)
            {
                await Task.Delay(250);
            }
        }

        Assert.NotNull(pad);
        Assert.True(pad!.IsController, $"SDL 没把它当手柄：{pad.Name}");
    }
}
