// Page sweep targets for the upstream probe.
//
// Responsible for: the list of upstream pages the `STARWARD_PROBE_PAGE=sweep` probe walks through, and which
//                  game each page is hosted with (pages read CurrentGameId from the navigation parameter).
// Not responsible for: navigation, logging or error handling — App.xaml.cs owns the loop.
// Update when: an upstream page is added to Features/ and it should join the render sweep.

// The sweep only exists in spike builds: it names upstream types, which the default build does not compile.
#if UPSTREAM_SPIKE

using System;
using System.Collections.Generic;
using Starward.Core;

namespace Starward.LinuxApp.Probes;

/// <summary>One page to host during the sweep, with the game it expects.</summary>
internal readonly record struct SweepTarget(string Name, Type PageType, GameBiz Biz);

internal static class PageSweep
{
    /// <summary>
    /// Representative pages per game: every directory that has a page but no other headless entry point.
    /// Settings/launcher/install are verked by their own probes, so they are not repeated here.
    /// </summary>
    public static IReadOnlyList<SweepTarget> Targets { get; } = new SweepTarget[]
    {
        // Genshin
        new("GachaLogPage", typeof(Starward.Features.Gacha.GachaLogPage), GameBiz.hk4e_cn),
        new("GenshinBeyondGachaPage", typeof(Starward.Features.Gacha.GenshinBeyondGachaPage), GameBiz.hk4e_cn),
        new("SelfQueryPage", typeof(Starward.Features.SelfQuery.SelfQueryPage), GameBiz.hk4e_cn),
        new("TravelersDiaryPage", typeof(Starward.Features.GameRecord.Genshin.TravelersDiaryPage), GameBiz.hk4e_cn),
        new("ScreenshotPage", typeof(Starward.Features.Screenshot.ScreenshotPage), GameBiz.hk4e_cn),
        new("SettingPage", typeof(Starward.Features.Setting.SettingPage), GameBiz.hk4e_cn),
        // Star Rail
        new("GameRecordPage", typeof(Starward.Features.GameRecord.GameRecordPage), GameBiz.hkrpg_cn),
        new("TrailblazeCalendarPage", typeof(Starward.Features.GameRecord.StarRail.TrailblazeCalendarPage), GameBiz.hkrpg_cn),
        new("ForgottenHallPage", typeof(Starward.Features.GameRecord.StarRail.ForgottenHallPage), GameBiz.hkrpg_cn),
        new("PureFictionPage", typeof(Starward.Features.GameRecord.StarRail.PureFictionPage), GameBiz.hkrpg_cn),
        new("ApocalypticShadowPage", typeof(Starward.Features.GameRecord.StarRail.ApocalypticShadowPage), GameBiz.hkrpg_cn),
        new("SimulatedUniversePage", typeof(Starward.Features.GameRecord.StarRail.SimulatedUniversePage), GameBiz.hkrpg_cn),
        new("ChallengePeakPage", typeof(Starward.Features.GameRecord.StarRail.ChallengePeakPage), GameBiz.hkrpg_cn),
        new("StygianOnslaughtPage", typeof(Starward.Features.GameRecord.Genshin.StygianOnslaughtPage), GameBiz.hkrpg_cn),
        // Zenless Zone Zero
        new("InterKnotMonthlyReportPage", typeof(Starward.Features.GameRecord.ZZZ.InterKnotMonthlyReportPage), GameBiz.nap_cn),
        new("ShiyuDefensePage", typeof(Starward.Features.GameRecord.ZZZ.ShiyuDefensePage), GameBiz.nap_cn),
        new("DeadlyAssaultPage", typeof(Starward.Features.GameRecord.ZZZ.DeadlyAssaultPage), GameBiz.nap_cn),
    };

    /// <summary>
    /// The nine sub pages SettingPage switches between. They are hosted one at a time to check that the
    /// settings surfaces read real values (paths, versions, drives) instead of just materializing.
    /// </summary>
    public static IReadOnlyList<Type> SettingPages { get; } =
    [
        typeof(Starward.Features.Setting.AboutSetting),
        typeof(Starward.Features.Setting.GeneralSetting),
        typeof(Starward.Features.Setting.DownloadSetting),
        typeof(Starward.Features.Setting.FileManageSetting),
        typeof(Starward.Features.Setting.ScreenshotSetting),
        typeof(Starward.Features.Setting.AdvancedSetting),
        typeof(Starward.Features.Setting.ToolboxSetting),
        typeof(Starward.Features.Setting.HotkeySetting),
        typeof(Starward.Features.Setting.GamepadControlSetting),
    ];
}

#endif
