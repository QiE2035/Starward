#if UPSTREAM_SPIKE
using System;
using System.IO;
using Starward.Core;
using Starward.Features.GameSetting;
using Starward.Linux.Platform;
using Starward.Features.GameSelector;
using Starward.Linux.GameSetting;
using Starward.Linux.Registry;

namespace Starward.LinuxApp.Probes;

/// <summary>
/// Spike-only entry points (<c>STARWARD_PROBE=...</c>) that run upstream code without the UI, so each platform
/// seam is measured instead of guessed.
/// </summary>
/// <remarks>
/// The whole file sits behind <c>UPSTREAM_SPIKE</c> because it calls upstream types the normal build does not
/// compile. Add a probe here rather than in <see cref="Program"/>: this file owns the diagnostics, Program only
/// dispatches.
/// </remarks>
internal static class UpstreamProbe
{
    /// <summary>Runs the probe named by <c>STARWARD_PROBE</c>, or returns null when none applies.</summary>
    public static int? TryRun() => Environment.GetEnvironmentVariable("STARWARD_PROBE") switch
    {
        "upstream-config" => RunConfig(),
        "upstream-db" => RunDatabase(),
        "upstream-registry" => RunRegistry(),
        "session-lock" => RunSessionLock(),
        _ => null,
    };


    /// <summary>Upstream <c>AppConfig.CheckEnviroment()</c>: the whole startup chain below the UI.</summary>
    private static int RunConfig()
    {
        try
        {
            Console.Error.WriteLine($"[upstream] xdg={Environment.GetEnvironmentVariable("XDG_DATA_HOME")} root={AppDataLayout.Root} config={AppDataLayout.ConfigPath} home={Environment.GetEnvironmentVariable("HOME")}");
            AppDataLayout.EnsureSeeded();
            AppConfig.CheckEnviroment();
            Console.Error.WriteLine($"[upstream] CheckEnviroment ok: cache={AppConfig.CacheFolder} data={AppConfig.UserDataFolder} config={AppConfig.ConfigPath}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[upstream] CheckEnviroment failed:\n{ex}");
            return 2;
        }
    }


    /// <summary>
    /// One read and one write through upstream <see cref="GameSettingService"/>: that is what "the settings page
    /// works" reduces to once the page itself renders.
    /// </summary>
    private static int RunRegistry()
    {
        try
        {
            AppDataLayout.EnsureSeeded();
            AppConfig.CheckEnviroment();
            var biz = new GameBiz(GameBiz.hk4e_cn);
            string prefix = Path.Combine(AppDataLayout.Root, "prefixes", "hk4e_cn", "pfx", "user.reg");
            Seed(prefix);

            var read = GameSettingService.GetGameResolutionSetting(biz);
            Console.Error.WriteLine($"[upstream] registry read: {read?.Width}x{read?.Height} fullscreen={read?.IsFullScreen}");

            GameSettingService.SetGameResolutionSetting(biz, new GraphicsSettings_PCResolution_h431323223
            {
                Width = 2560,
                Height = 1440,
                IsFullScreen = false,
            });
            var written = GameSettingService.GetGameResolutionSetting(biz);

            var file = WineRegistryFile.Load(prefix);
            string key = GraphicsSetting.KeyPath(biz);
            Console.Error.WriteLine($"[upstream] registry write: {written?.Width}x{written?.Height} fullscreen={written?.IsFullScreen}; file says {file.GetDWord(key, GraphicsSetting.ResolutionWidth)}x{file.GetDWord(key, GraphicsSetting.ResolutionHeight)}");

            bool ok = written is { Width: 2560, Height: 1440, IsFullScreen: false };
            Console.Error.WriteLine(ok ? "[upstream] registry seam ok" : "[upstream] registry seam FAILED");
            return ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[upstream] registry probe failed:\n{ex}");
            return 2;
        }
    }


    /// <summary>Database probe: does a GameEntry row survive the round trip through upstream <c>GameEntryService</c>?</summary>
    private static int RunDatabase()
    {
        try
        {
            AppDataLayout.EnsureSeeded();
            AppConfig.CheckEnviroment();
            var biz = new GameBiz(GameBiz.hk4e_cn);
            var gameId = Starward.Core.HoYoPlay.GameId.FromGameBiz(biz);
            string install = Path.Combine(AppConfig.UserDataFolder!, "probe-game", "hk4e_cn");
            Directory.CreateDirectory(install);
            GameEntryService.SetInstallPath(gameId, "hyp_cn", install, false);
            var entry = GameEntryService.GetFromId(gameId);
            Console.Error.WriteLine($"[upstream] db entry after write: {entry?.GameId} path={entry?.InstallPath}");
            var local = Starward.Features.GameLauncher.GameLauncherService.GetGameInstallPath(gameId);
            Console.Error.WriteLine($"[upstream] launcher install path: {local}");
            return entry?.InstallPath == install ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[upstream] db probe failed:\n{ex}");
            return 2;
        }
    }


    /// <summary>Writes a prefix registry the way the game would leave it after one launch.</summary>
    private static void Seed(string prefix)
    {
        if (File.Exists(prefix))
        {
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(prefix)!);
        File.WriteAllText(prefix, """
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            [Software\\miHoYo\\\x539f\x795e] 1795560444
            "Screenmanager Is Fullscreen mode_h3981298716"=dword:00000001
            "Screenmanager Resolution Width_h182942802"=dword:00000780
            "Screenmanager Resolution Height_h2627697771"=dword:00000438
            """);
        Console.Error.WriteLine($"[upstream] seeded {prefix}");
    }


    /// <summary>
    /// Waits for login1's Lock/Unlock on the session bus and prints each one. A real desktop emits them from its
    /// lock screen; the probe can also inject one with
    /// <c>gdbus emit --session --object-path /org/freedesktop/login1 --signal org.freedesktop.login1.Manager.Lock</c>,
    /// which proves the subscription wiring without locking the actual session.
    /// </summary>
    private static int RunSessionLock()
    {
        SessionLockMonitor.Locked += (_, _) => Console.Error.WriteLine("[session] lock");
        SessionLockMonitor.Unlocked += (_, _) => Console.Error.WriteLine("[session] unlock");
        SessionLockMonitor.StartAsync().GetAwaiter().GetResult();
        Console.Error.WriteLine("[session] listening");
        System.Threading.Thread.Sleep(TimeSpan.FromSeconds(15));
        Console.Error.WriteLine("[session] done");
        return 0;
    }
}
#endif
