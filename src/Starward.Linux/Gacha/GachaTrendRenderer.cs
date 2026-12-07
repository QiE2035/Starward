using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Starward.Core;

namespace Starward.Linux.Gacha;

/// <summary>
/// Draws a pull-history trend: one line per pool, one point per day.
/// </summary>
/// <remarks>
/// The chart answers "when did I pull", which the summary bars cannot: they only total a pool. Days without
/// pulls sit on the baseline instead of being skipped, so a gap reads as a gap. Kept separate from
/// <see cref="GachaChartRenderer"/> because the layout is entirely different (axes and polylines, not bars).
/// </remarks>
public static class GachaTrendRenderer
{
    private const int Padding = 32;
    private const int HeaderHeight = 96;
    private const int FooterHeight = 76;
    private const int AxisWidth = 64;

    private static readonly SKColor[] SeriesColors =
    [
        new(92, 140, 214),
        new(226, 184, 96),
        new(126, 200, 160),
        new(206, 128, 176),
        new(120, 176, 226),
        new(200, 156, 120),
    ];

    private static readonly SKColor AxisColor = new(74, 82, 96);


    /// <param name="trend">Series to draw, oldest day first.</param>
    /// <param name="uid">Account shown in the heading.</param>
    /// <param name="width">Canvas width; height is fixed for a month of data.</param>
    /// <param name="fontFamily">Overrides the CJK font when the system has a different one.</param>
    public static SKBitmap Render(GachaTrend trend, long uid, GameBiz biz, int width = 720, int height = 360, string? fontFamily = null)
    {
        ArgumentNullException.ThrowIfNull(trend);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 320);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 200);

        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var fonts = new GachaChartRenderer.ChartFonts(fontFamily);
        canvas.Clear(GachaChartRenderer.Background);

        int days = Math.Max(1, trend.Days);
        using (var title = new SKPaint { Color = GachaChartRenderer.TextColor, IsAntialias = true })
        {
            canvas.DrawText($"UID {uid} · 抽卡趋势", Padding, Padding + 38, fonts.Title, title);
            canvas.DrawText($"{biz.Value} · 近 {days} 天 · 共 {trend.Total} 抽"
                + $"（{trend.FirstDay:yyyy-MM-dd} 起）", Padding, Padding + 72, fonts.Meta, title);
        }

        var plot = new SKRect(Padding + AxisWidth, Padding + HeaderHeight, width - Padding, height - FooterHeight);

        if (trend.Total == 0)
        {
            using var empty = new SKPaint { Color = GachaChartRenderer.MutedColor, IsAntialias = true };
            canvas.DrawText("这段时间没有抽卡记录", plot.Left, plot.Top + 24, fonts.Label, empty);
            return bitmap;
        }

        int peak = Math.Max(1, trend.Series.Max(x => x.Peak));

        using (var axis = new SKPaint { Color = AxisColor, IsAntialias = false, StrokeWidth = 1 })
        {
            // Baseline plus a gridline at the peak, labelled so the height means something.
            canvas.DrawLine(plot.Left, plot.Bottom, plot.Right, plot.Bottom, axis);
            canvas.DrawLine(plot.Left, plot.Top, plot.Right, plot.Top, axis);
            using var label = new SKPaint { Color = GachaChartRenderer.MutedColor, IsAntialias = true };
            canvas.DrawText("0", plot.Left - 28, plot.Bottom + 6, fonts.Meta, label);
            canvas.DrawText($"{peak}", plot.Left - 28 - (peak > 99 ? 12 : 0), plot.Top + 6, fonts.Meta, label);
        }

        float stepX = days <= 1 ? 0 : (plot.Width) / (days - 1);
        for (int s = 0; s < trend.Series.Count; s++)
        {
            var series = trend.Series[s];
            using var line = new SKPaint
            {
                Color = SeriesColors[s % SeriesColors.Length],
                IsAntialias = true,
                StrokeWidth = 2.5f,
                Style = SKPaintStyle.Stroke,
            };
            using var dot = new SKPaint
            {
                Color = SeriesColors[s % SeriesColors.Length],
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
            };

            var path = new SKPath();
            bool started = false;
            for (int i = 0; i < series.Days.Count; i++)
            {
                float x = plot.Left + stepX * i;
                float y = plot.Bottom - (plot.Height * (series.Days[i] / (float)peak));
                if (!started)
                {
                    path.MoveTo(x, y);
                    started = true;
                }
                else
                {
                    path.LineTo(x, y);
                }
                if (series.Days[i] > 0)
                {
                    canvas.DrawCircle(x, y, 3f, dot);
                }
            }
            canvas.DrawPath(path, line);
            path.Dispose();
        }

        // Legend: pool name in the series colour, so the lines need no markers.
        float legendY = height - FooterHeight + 34;
        float legendX = plot.Left;
        for (int s = 0; s < trend.Series.Count; s++)
        {
            var series = trend.Series[s];
            using var paint = new SKPaint { Color = SeriesColors[s % SeriesColors.Length], IsAntialias = true };
            string text = $"{GachaPoolName.For(biz, series.GachaType)} {series.Total}";
            canvas.DrawText(text, legendX, legendY, fonts.Meta, paint);
            legendX += fonts.Meta.MeasureText(text) + 18;
        }

        using (var footer = new SKPaint { Color = GachaChartRenderer.MutedColor, IsAntialias = true })
        {
            canvas.DrawText("数据来自本地抽卡表，未联网", Padding, height - 14, fonts.Meta, footer);
        }

        return bitmap;
    }
}
