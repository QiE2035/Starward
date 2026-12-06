using System;
using System.Collections.Generic;
using Starward.Core.GameRecord.Genshin.SpiralAbyss;
using Starward.Core.GameRecord.StarRail.ForgottenHall;
using Starward.Core.GameRecord.ZZZ.ShiyuDefense;
using Starward.Linux.GameRecord;
using Xunit;

namespace Starward.Tests.GameRecord;

/// <summary>
/// The boards are pure functions of the API models, so each case builds the model by hand: no cookie, no
/// network, and the assertions can name the exact line the page prints.
/// </summary>
public class RecordReportTests
{
    [Fact]
    public void A_spiral_abyss_run_becomes_stars_and_floors()
    {
        var info = new SpiralAbyssInfo
        {
            Uid = 501051152,
            ScheduleId = 120,
            IsUnlock = true,
            TotalStar = 33,
            MaxFloor = "12-3",
            TotalBattleCount = 12,
            TotalWinCount = 11,
            StartTime = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.FromHours(8)),
            EndTime = new DateTimeOffset(2026, 12, 16, 4, 0, 0, TimeSpan.FromHours(8)),
            RevealRank = new List<SpiralAbyssRank>(),
            Floors = new List<SpiralAbyssFloor>
            {
                new() { Index = 11, IsUnlock = true, Star = 9, MaxStar = 9 },
                new() { Index = 12, IsUnlock = true, Star = 6, MaxStar = 9 },
                new() { Index = 13, IsUnlock = false, Star = 0, MaxStar = 9 },
            },
        };

        RecordBoard board = RecordReport.ForSpiralAbyss(info);

        Assert.Equal("深境螺旋", board.Title);
        Assert.Contains(board.Rows, r => r.Label == "总星数" && r.Value == "33/18");
        Assert.Contains(board.Rows, r => r.Label == "最深抵达" && r.Value == "12-3");
        Assert.Contains(board.Rows, r => r.Label == "第 12 层" && r.Value == "6/9 星");
        Assert.DoesNotContain(board.Rows, r => r.Label == "第 13 层");
        Assert.NotNull(board.Period);
    }


    [Fact]
    public void A_locked_abyss_is_an_empty_board()
    {
        RecordBoard board = RecordReport.ForSpiralAbyss(new SpiralAbyssInfo { IsUnlock = false });

        Assert.True(board.IsEmpty);
        Assert.Null(board.Period);
    }


    [Fact]
    public void A_missing_abyss_response_is_an_empty_board()
    {
        Assert.True(RecordReport.ForSpiralAbyss(null).IsEmpty);
    }


    [Fact]
    public void A_forgotten_hall_run_shows_the_extra_stars()
    {
        var info = new ForgottenHallInfo
        {
            HasData = true,
            StarNum = 30,
            ExtraStarNum = 3,
            MaxFloor = "12",
            BattleNum = 8,
            ScheduleId = 77,
            Metas = new List<ForgottenHallMeta>
            {
                new() { ScheduleId = 77, Name = "混沌回忆·尘世乐土" },
            },
            BeginTime = new DateTime(2026, 12, 1),
            EndTime = new DateTime(2026, 12, 15),
        };

        RecordBoard board = RecordReport.ForForgottenHall(info);

        Assert.Contains(board.Rows, r => r.Label == "星数" && r.Value == "30 (+3)");
        Assert.Contains(board.Rows, r => r.Label == "最高层" && r.Value == "12");
        Assert.Contains(board.Rows, r => r.Label == "本期名称" && r.Value == "混沌回忆·尘世乐土");
    }


    [Fact]
    public void A_forgotten_hall_without_a_run_is_empty()
    {
        Assert.True(RecordReport.ForForgottenHall(new ForgottenHallInfo { HasData = false }).IsEmpty);
        Assert.True(RecordReport.ForForgottenHall(null, "虚构叙事").IsEmpty);
    }


    [Fact]
    public void A_shiyu_defence_run_shows_layers_and_ratings()
    {
        var wrapper = new ShiyuDefenseWrapper
        {
            InfoV1 = new ShiyuDefenseInfo
            {
                HasData = true,
                MaxLayer = 8,
                RatingSTimes = 12,
                RatingATimes = 3,
                FastLayerTime = 95,
                BeginTime = new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.FromHours(8)),
                EndTime = new DateTimeOffset(2026, 12, 16, 4, 0, 0, TimeSpan.FromHours(8)),
                AllFloorDetail = new List<ShiyuDefenseFloorDetail> { new(), new() },
            },
        };

        RecordBoard board = RecordReport.ForShiyuDefense(wrapper);

        Assert.Equal("式舆防卫战", board.Title);
        Assert.Contains(board.Rows, r => r.Label == "最深层数" && r.Value == "8");
        Assert.Contains(board.Rows, r => r.Label == "最快通关" && r.Value == "95 秒");
        Assert.Contains(board.Rows, r => r.Label == "楼层" && r.Value == "2 层有记录");
    }


    [Fact]
    public void A_shiyu_defence_without_a_run_is_empty()
    {
        Assert.True(RecordReport.ForShiyuDefense(new ShiyuDefenseWrapper()).IsEmpty);
        Assert.True(RecordReport.ForShiyuDefense(null).IsEmpty);
    }


    [Fact]
    public void The_empty_board_still_prints_a_line()
    {
        RecordBoard board = RecordReport.Empty("深境螺旋");

        Assert.False(board.IsEmpty);
        Assert.Equal("状态", board.Rows[0].Label);
        Assert.Contains("还没有记录", board.Rows[0].Value);
    }
}
