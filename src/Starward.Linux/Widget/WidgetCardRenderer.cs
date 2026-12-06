using SkiaSharp;

namespace Starward.Linux.Widget;

/// <summary>One value row inside the lower panel.</summary>
public sealed record WidgetRow(string Label, string Value, string? IconPath = null, SKColor? ValueColor = null);

/// <summary>
/// Everything the card needs, independent of any Windows type.
/// </summary>
/// <remarks>
/// Mirrors the fields the WinUI painter reads from <c>WidgetCardModel</c>; the adapter from that
/// model comes with the feature migration, so this type stays free of WinUI.
/// </remarks>
public sealed record WidgetCardSpec
{
    /// <summary>Layout key: <c>genshin</c>, <c>starrail</c> or <c>zzz</c>.</summary>
    public string Game { get; init; } = "genshin";

    public string Nickname { get; init; } = "";

    public string? AvatarPath { get; init; }

    /// <summary>Background artwork; the card crops it to cover the 600x608 canvas.</summary>
    public string? ArtPath { get; init; }

    public string? UpdatedAt { get; init; }

    public int Stamina { get; init; }

    public int StaminaMax { get; init; }

    public string? RefillText { get; init; }

    public IReadOnlyList<WidgetRow> Rows { get; init; } = [];

    /// <summary>Used when no artwork is configured, matching the widget palette's default.</summary>
    public SKColor BaseColor { get; init; } = new(58, 76, 108);
}

/// <summary>
/// Paints the 300x304 widget design at 2x into a 600x608 bitmap, the Skia successor of
/// <c>WidgetCardPainter</c> (Win2D).
/// </summary>
public static class WidgetCardRenderer
{
    public const int Width = 600;

    public const int Height = 608;

    private const float PanelY = 354f;
    private const float PanelH = 244f;
    private const float PanelRadius = 32f;
    private const float RowHeight = 56f;

    /// <summary>
    /// Panel geometry and the extra shapes each game layout adds; values mirror the Win2D
    /// `PanelStyle` instances in <c>WidgetCardPainter</c>.
    /// </summary>
    private readonly record struct Layout(float PanelX, float PanelW, float PadLeft, float PadRight, bool Zzz)
    {
        public static Layout For(string game) => game switch
        {
            "zzz" => new Layout(12f, 576f, 18f, 18f, Zzz: true),
            _ => new Layout(14f, 572f, 24f, 20f, Zzz: false),
        };
    }

    /// <summary>Render the card. Caller owns the bitmap.</summary>
    public static SKBitmap Render(WidgetCardSpec spec, string? fontFamily = null)
    {
        var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var fonts = new CardFonts(fontFamily);

        canvas.Clear(spec.BaseColor);
        var layout = Layout.For(spec.Game);
        DrawArt(canvas, spec, fonts);
        if (layout.Zzz)
        {
            DrawZzzBase(canvas, spec);
        }
        DrawAccountChip(canvas, spec, fonts);
        DrawUpdatedAt(canvas, spec, fonts);
        DrawStamina(canvas, spec, fonts);
        DrawRowsPanel(canvas, spec, fonts, layout);

        canvas.Flush();
        return bitmap;
    }

    /// <summary>
    /// ZZZ fades the artwork into the base colour from mid-card down, then lays a near-black panel
    /// over the lower half so its info block reads like the in-game widget.
    /// </summary>
    private static void DrawZzzBase(SKCanvas canvas, WidgetCardSpec spec)
    {
        using var fade = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 271f),
                new SKPoint(0, Height),
                [spec.BaseColor.WithAlpha(0), spec.BaseColor],
                [0f, 1f],
                SKShaderTileMode.Clamp),
        };
        canvas.DrawRect(SKRect.Create(0, 271f, Width, Height - 271f), fade);

        using var lightBase = new SKPaint { Color = new SKColor(0x2D, 0x2D, 0x2B, 227), IsAntialias = true };
        canvas.DrawRoundRect(SKRect.Create(12f, 271f, Width - 24f, Height - 271f), 22f, 22f, lightBase);
    }

    // ---------------------------------------------------------------- art

    private static void DrawArt(SKCanvas canvas, WidgetCardSpec spec, CardFonts fonts)
    {
        if (!string.IsNullOrEmpty(spec.ArtPath))
        {
            using var art = TryDecode(spec.ArtPath);
            if (art is not null)
            {
                // Cover: scale until both sides are filled, centre the overflow.
                float scale = Math.Max(Width / (float)art.Width, Height / (float)art.Height);
                float w = art.Width * scale;
                float h = art.Height * scale;
                using var image = SKImage.FromBitmap(art);
                canvas.DrawImage(image, SKRect.Create((Width - w) / 2f, 0, w, h), SKSamplingOptions.Default, paint: null);
            }
        }

        // Vertical shade so the chip and the panel keep contrast over any artwork.
        using var shade = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, Height),
                [new SKColor(0, 0, 0, 40), new SKColor(0, 0, 0, 150), new SKColor(0, 0, 0, 200)],
                [0f, 0.55f, 1f],
                SKShaderTileMode.Clamp),
        };
        canvas.DrawRect(SKRect.Create(0, 0, Width, Height), shade);
    }

    // --------------------------------------------------------------- chip

    private static void DrawAccountChip(SKCanvas canvas, WidgetCardSpec spec, CardFonts fonts)
    {
        const float x = 24f, y = 14f, height = 60f, radius = 30f;
        const float avatarSize = 48f, gap = 10f, padLeft = 4f, padRight = 16f;
        const float nameSize = 24f;

        var name = Ellipsize(canvas, fonts.Name, spec.Nickname, nameSize, maxWidth: 240f);
        float nameWidth = fonts.Name.MeasureText(name);
        float chipWidth = Math.Min(320f, padLeft + avatarSize + gap + nameWidth + padRight);

        using var chipPaint = new SKPaint { Color = new SKColor(0, 0, 0, 128), IsAntialias = true };
        canvas.DrawRoundRect(SKRect.Create(x, y, chipWidth, height), radius, radius, chipPaint);

        float avatarLeft = x + padLeft;
        float centreX = avatarLeft + avatarSize / 2f;
        float centreY = y + height / 2f;
        float imageRadius = avatarSize / 2f - 4f;

        using var circle = new SKPaint { Color = new SKColor(255, 255, 255, 20), IsAntialias = true };
        canvas.DrawCircle(centreX, centreY, imageRadius, circle);

        var avatar = spec.AvatarPath is null ? null : TryDecode(spec.AvatarPath);
        if (avatar is not null)
        {
            using (avatar)
            {
                canvas.Save();
                canvas.ClipPath(Circle(centreX, centreY, imageRadius), antialias: true);
                DrawCover(canvas, avatar, centreX - imageRadius, centreY - imageRadius, imageRadius * 2f);
                canvas.Restore();
            }
        }
        else
        {
            using var placeholder = new SKPaint { Color = SKColors.White, IsAntialias = true };
            var initial = FirstTextElement(spec.Nickname);
            fonts.Initial.MeasureText(initial, out var bounds);
            canvas.DrawText(initial.Length == 0 ? "?" : initial, centreX - bounds.MidX, centreY - bounds.MidY, fonts.Initial, placeholder);
        }

        using var namePaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        fonts.Name.MeasureText(name, out var nameBounds);
        canvas.DrawText(name, avatarLeft + avatarSize + gap, centreY - nameBounds.MidY, fonts.Name, namePaint);
    }

    // ---------------------------------------------------------- updated at

    private static void DrawUpdatedAt(SKCanvas canvas, WidgetCardSpec spec, CardFonts fonts)
    {
        if (string.IsNullOrWhiteSpace(spec.UpdatedAt))
        {
            return;
        }

        var text = spec.UpdatedAt;
        float width = fonts.Small.MeasureText(text);
        using var paint = new SKPaint { Color = new SKColor(255, 255, 255, 174), IsAntialias = true };
        canvas.DrawText(text, 576f - width, 30f, fonts.Small, paint);
    }

    // ------------------------------------------------------------ stamina

    private static void DrawStamina(SKCanvas canvas, WidgetCardSpec spec, CardFonts fonts)
    {
        // The Win2D painter loads the game's stamina icon; a soft diamond keeps the slot occupied
        // when the asset pack is not installed.
        using var iconPaint = new SKPaint { Color = new SKColor(255, 255, 255, 71), IsAntialias = true, Style = SKPaintStyle.Fill };
        var icon = new SKPath();
        icon.MoveTo(48, 284);
        icon.LineTo(72, 308);
        icon.LineTo(48, 332);
        icon.LineTo(24, 308);
        icon.Close();
        canvas.DrawPath(icon, iconPaint);

        const float textX = 80f;
        var value = spec.Stamina.ToString();
        using var valuePaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(value, textX, 314f, fonts.Stamina, valuePaint);

        float valueWidth = fonts.Stamina.MeasureText(value);
        using var maxPaint = new SKPaint { Color = new SKColor(255, 255, 255, 204), IsAntialias = true };
        canvas.DrawText("/" + spec.StaminaMax, textX + valueWidth, 314f, fonts.Meta, maxPaint);

        if (!string.IsNullOrEmpty(spec.RefillText))
        {
            using var refillPaint = new SKPaint { Color = new SKColor(255, 255, 255, 214), IsAntialias = true };
            canvas.DrawText(spec.RefillText, textX, 342f, fonts.Meta, refillPaint);
        }
    }

    // ---------------------------------------------------------------- rows

    private static void DrawRowsPanel(SKCanvas canvas, WidgetCardSpec spec, CardFonts fonts, Layout layout)
    {
        using var panel = new SKPaint { Color = new SKColor(0, 0, 0, 90), IsAntialias = true };
        canvas.DrawRoundRect(SKRect.Create(layout.PanelX, PanelY, layout.PanelW, PanelH), PanelRadius, PanelRadius, panel);

        float y = PanelY + 10f;
        foreach (var row in spec.Rows.Take(4))
        {
            float centreY = y + RowHeight / 2f;

            var icon = row.IconPath is null ? null : TryDecode(row.IconPath);
            if (icon is not null)
            {
                using (icon)
                {
                    DrawCover(canvas, icon, layout.PadLeft, centreY - 17f, 34f);
                }
            }
            else
            {
                using var dot = new SKPaint { Color = new SKColor(255, 255, 255, 60), IsAntialias = true };
                canvas.DrawCircle(layout.PadLeft + 17f, centreY, 17f, dot);
            }

            using var labelPaint = new SKPaint { Color = new SKColor(255, 255, 255, 216), IsAntialias = true };
            fonts.Label.MeasureText(row.Label, out var labelBounds);
            canvas.DrawText(row.Label, layout.PadLeft + 34f + 12f, centreY - labelBounds.MidY, fonts.Label, labelPaint);

            using var valuePaint = new SKPaint { Color = row.ValueColor ?? SKColors.White, IsAntialias = true };
            float valueWidth = fonts.Value.MeasureText(row.Value);
            fonts.Value.MeasureText(row.Value, out var valueBounds);
            canvas.DrawText(row.Value, layout.PanelX + layout.PanelW - layout.PadRight - valueWidth, centreY - valueBounds.MidY, fonts.Value, valuePaint);

            y += RowHeight;
        }
    }

    // ------------------------------------------------------------ helpers

    private static SKPath Circle(float cx, float cy, float r)
    {
        var path = new SKPath();
        path.AddCircle(cx, cy, r);
        return path;
    }

    private static void DrawCover(SKCanvas canvas, SKBitmap bitmap, float x, float y, float size)
    {
        float scale = Math.Max(size / bitmap.Width, size / bitmap.Height);
        float w = bitmap.Width * scale;
        float h = bitmap.Height * scale;
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, SKRect.Create(x + (size - w) / 2f, y + (size - h) / 2f, w, h), SKSamplingOptions.Default, paint: null);
    }

    private static SKBitmap? TryDecode(string path)
    {
        try
        {
            return SKBitmap.Decode(LoadBytes(path));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[] LoadBytes(string path) => File.ReadAllBytes(path);

    private static string Ellipsize(SKCanvas canvas, SKFont font, string text, float size, float maxWidth)
    {
        if (font.MeasureText(text) <= maxWidth)
        {
            return text;
        }

        var trimmed = text;
        while (trimmed.Length > 1 && font.MeasureText(trimmed + "…") > maxWidth)
        {
            trimmed = trimmed[..^1];
        }
        return trimmed + "…";
    }

    /// <summary>First grapheme, used for the avatar placeholder.</summary>
    internal static string FirstTextElement(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        return enumerator.MoveNext() ? (string)enumerator.Current : "";
    }

    /// <summary>Typefaces for one card render, disposed together.</summary>
    private sealed class CardFonts : IDisposable
    {
        private const string DefaultFamily = "Noto Sans CJK SC";

        private readonly SKTypeface _typeface;
        private readonly SKTypeface _bold;

        public CardFonts(string? family)
        {
            var name = family ?? DefaultFamily;
            _typeface = SKTypeface.FromFamilyName(name) ?? SKTypeface.Default;
            _bold = SKTypeface.FromFamilyName(name, SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? _typeface;

            Name = new SKFont(_typeface, 24f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Small = new SKFont(_typeface, 20f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Stamina = new SKFont(_bold, 40f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Meta = new SKFont(_typeface, 22f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Label = new SKFont(_typeface, 26f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Value = new SKFont(_bold, 28f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
            Initial = new SKFont(_bold, 24f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
        }

        public SKFont Name { get; }

        public SKFont Small { get; }

        public SKFont Stamina { get; }

        public SKFont Meta { get; }

        public SKFont Label { get; }

        public SKFont Value { get; }

        public SKFont Initial { get; }

        public void Dispose()
        {
            Name.Dispose();
            Small.Dispose();
            Stamina.Dispose();
            Meta.Dispose();
            Label.Dispose();
            Value.Dispose();
            Initial.Dispose();
            _bold.Dispose();
            _typeface.Dispose();
        }
    }
}
