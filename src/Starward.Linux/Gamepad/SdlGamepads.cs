using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Silk.NET.SDL;

namespace Starward.Linux.Gamepad;

/// <summary>A joystick SDL reports. SDL has already resolved the controller mapping, so no evdev bitmap parsing.</summary>
public sealed record SdlGamepad(int Index, string Name, bool IsController);


/// <summary>
/// SDL's gamepad layer, which replaces the hand-written evdev reader. SDL owns device discovery, button
/// numbering and hot-plug; this file only answers "which pads exist" and lends out the API for the reader loop.
/// </summary>
public static class SdlGamepads
{
     private const int InitFlags = (int)(Sdl.InitEvents | Sdl.InitJoystick | Sdl.InitGamecontroller);

    private static readonly Sdl Api = Sdl.GetApi();
    private static readonly object Gate = new();

    private static bool _initialized;
    private static int _readers;


    /// <summary>Every joystick SDL can see, in SDL's index order.</summary>
    public static IReadOnlyList<SdlGamepad> List()
    {
        EnsureInit();
        List<SdlGamepad> result = [];
        int count = Api.NumJoysticks();
        for (int i = 0; i < count; i++)
        {
            string name = Api.JoystickNameForIndexS(i) ?? $"#{i}";
            result.Add(new SdlGamepad(i, name, Api.IsGameController(i) == SdlBool.True));
        }
        return result;
    }


    /// <summary>The first device SDL maps as a game controller, or null when none does.</summary>
    public static SdlGamepad? Default()
    {
        foreach (SdlGamepad pad in List())
        {
            if (pad.IsController)
            {
                return pad;
            }
        }
        return null;
    }


    /// <summary>
    /// Takes a reference on the shared SDL context and returns it for polling. SDL is process-wide, so several
    /// readers share one init/quit pair instead of fighting over it.
    /// </summary>
    internal static Sdl BeginReading()
    {
        EnsureInit();
        lock (Gate)
        {
            _readers++;
        }
        return Api;
    }


    internal static void EndReading()
    {
        lock (Gate)
        {
            _readers = Math.Max(0, _readers - 1);
        }
    }


    private static void EnsureInit()
    {
        lock (Gate)
        {
            if (_initialized)
            {
                return;
            }
            if (Api.Init(InitFlags) != 0)
            {
                throw new IOException($"SDL 初始化失败：{Api.GetErrorS()}——手柄需要可访问的 /dev/input。");
            }
            _initialized = true;
        }
    }
}
