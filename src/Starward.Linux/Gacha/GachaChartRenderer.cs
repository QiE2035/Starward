using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Starward.Core;

namespace Starward.Linux.Gacha;

/// <summary>
/// Display names for pool ids, per game.
/// </summary>
/// <remarks>
/// The ids are the ones the games put in their own log URLs; there is no API that translates them, so the
/// table is local. Unknown ids fall back to the bare number instead of hiding the pool.
/// </remarks>
public static class GachaPoolName
{
    private static readonly Dictionary<string, Dictionary<int, string>> Names = new()
    {
        ["hk4e"] = new()
        {
            [100] = "新手祈愿",
            [200] = "常驻祈愿",
            [301] = "角色活动祈愿",
            [302] = "武器活动祈愿",
            [400] = "集录祈愿",
        },
        ["hkrpg"] = new()
        {
            [1] = "常驻跃迁",
            [2] = "新手跃迁",
            [11] = "角色活动跃迁",
            [12] = "光锥活动跃迁",
        },
        ["nap"] = new()
        {
            [1] = "常驻频段",
            [2] = "独家频段",
            [3] = "音擎频段",
            [5] = "邦布频段",
        },
    };

    public static string For(GameBiz biz, int gachaType)
        => For(biz.Game, gachaType);

    public static string For(string game, int gachaType)
        => Names.TryGetValue(game, out var map) && map.TryGetValue(gachaType, out var name)
            ? name
            : $"{gachaType} 号卡池";
}


/// <summary>
/// Draws the gacha summary as a horizontal bar chart.
/// </summary>
/// <remarks>
/// Same reason as the widget: the Windows build painted this with Win2D, which does not exist here, so the
/// chart is redrawn with Skia. One image per account, bars in pull-count order, five-star pools called out on
/// the right, so a screenshot answers "how much have I pulled" at a glance.
/// </remarks>
public static class GachaChartRenderer
{
    private const int Padding = 32;
    private const int BarHeight = 34;
    private const int BarGap = 18;
    private const int HeaderHeight = 96;
    private const int FooterHeight = 48;

    internal static readonly SKColor Background = new(28, 32, 40);
    internal static readonly SKColor BarColor = new(92, 140, 214);
    internal static readonly SKColor FiveStarColor = new(226, 184, 96);
    internal static readonly SKColor TextColor = new(232, 236, 244);
    internal static readonly SKColor MutedColor = new(158, 168, 184);

    /// <param name="summary">Counters to draw; only buckets of <paramref name="uid"/> are used.</param>
    /// <param name="uid">Account shown in the image.</param>
    /// <param name="width">Canvas width in pixels; height follows the number of pools.</param>
    public static SKBitmap Render(GachaSummary summary, long uid, GameBiz biz, int width = 720, string? fontFamily = null)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 320);

        var buckets = summary.ForUid(uid);
        int height = Padding + HeaderHeight + Math.Max(1, buckets.Count) * (BarHeight + BarGap) + FooterHeight;

        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var fonts = new ChartFonts(fontFamily);

        canvas.Clear(Background);

        using (var paint = new SKPaint { Color = TextColor, IsAntialias = true })
        {
            canvas.DrawText($"UID {uid}", Padding, Padding + 40, fonts.Title, paint);
            canvas.DrawText($"{biz.Value} · 共 {buckets.Sum(x => x.Total)} 抽 · {buckets.Sum(x => x.FiveStar)} 个五星",
                Padding, Padding + 74, fonts.Meta, paint);
        }

        if (buckets.Count == 0)
        {
            using var empty = new SKPaint { Color = MutedColor, IsAntialias = true };
            canvas.DrawText("这个账号还没有抽卡记录", Padding, Padding + HeaderHeight + 28, fonts.Label, empty);
            return bitmap;
        }

        int max = buckets.Max(x => x.Total);
        double scale = (double)max;
        // The right column holds the count and the five-star note, so the bars stop well short of the edge;
        // with the bars free to reach the margin the two texts used to land on top of each other.
        int left = Padding + 168;
        int right = width - Padding;
        int barWidthSpace = Math.Max(40, right - left - 230);

        for (int i = 0; i < buckets.Count; i++)
        {
            var bucket = buckets[i];
            int top = Padding + HeaderHeight + i * (BarHeight + BarGap);

            using var label = new SKPaint { Color = TextColor, IsAntialias = true };
            canvas.DrawText(GachaPoolName.For(biz, bucket.GachaType), Padding, top + BarHeight - 8, fonts.Label, label);

            float value = (float)(barWidthSpace * (bucket.Total / scale));
            var rect = new SKRoundRect(new SKRect(left, top, left + Math.Max(2, value), top + BarHeight), 8);
            using var bar = new SKPaint { Color = BarColor, IsAntialias = true };
            canvas.DrawRoundRect(rect, bar);

            using var count = new SKPaint { Color = TextColor, IsAntialias = true };
            canvas.DrawText($"{bucket.Total} 抽", left + Math.Max(2, value) + 12, top + BarHeight - 8, fonts.Label, count);

            if (bucket.FiveStar > 0)
            {
                using var five = new SKPaint { Color = FiveStarColor, IsAntialias = true };
                string text = bucket.PullsPerFiveStar is { } avg
                    ? $"五星 {bucket.FiveStar} · 均 {avg:0.#} 抽"
                    : $"五星 {bucket.FiveStar}";
                canvas.DrawText(text, right - fonts.Meta.MeasureText(text), top + BarHeight - 8, fonts.Meta, five);
            }
        }

        using (var footer = new SKPaint { Color = MutedColor, IsAntialias = true })
        {
            canvas.DrawText("数据来自本地抽卡表，未联网", Padding, height - 18, fonts.Meta, footer);
        }

        return bitmap;
    }

    internal sealed class ChartFonts : IDisposable
    {
        private const string DefaultFamily = "Noto Sans CJK SC";

        private readonly SKTypeface _typeface;
        private readonly SKTypeface _bold;

        public ChartFonts(string? family)
        {
            string name = family ?? DefaultFamily;
            _typeface = SKTypeface.FromFamilyName(name) ?? SKTypeface.Default;
            _bold = SKTypeface.FromFamilyName(name, SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? _typeface;

            Title = new SKFont(_bold, 30f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Label = new SKFont(_typeface, 22f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Meta = new SKFont(_typeface, 18f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
        }

        public SKFont Title { get; }

        public SKFont Label { get; }

        public SKFont Meta { get; }

        public void Dispose()
        {
            Title.Dispose();
            Label.Dispose();
            Meta.Dispose();
            _bold.Dispose();
            _typeface.Dispose();
        }
    }
}
