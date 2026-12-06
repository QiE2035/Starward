using System;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Starward.Core;
using Starward.Linux.Registry;

namespace Starward.Linux.GameSetting;

/// <summary>Window size and mode as the game stores it.</summary>
/// <param name="Width">Framebuffer width in pixels.</param>
/// <param name="Height">Framebuffer height in pixels.</param>
/// <param name="IsFullScreen">Whether the game starts fullscreen.</param>
public sealed record ResolutionSetting(int Width, int Height, bool IsFullScreen)
{
    /// <summary>"1920 × 1080 · 全屏" for display, or "未知" when nothing was read.</summary>
    public string Describe() => $"{Width} × {Height} · {(IsFullScreen ? "全屏" : "窗口")}";
}


/// <summary>
/// Reads and writes the graphics settings the games keep in the prefix registry.
/// </summary>
/// <remarks>
/// The key names and per-game layouts mirror the upstream project (Genshin keeps three DWORDs, the others also
/// keep a JSON blob that repeats the same numbers). Genshin's frame-rate setting lives in its in-game graphics
/// preset instead of the registry, so only StarRail's <c>GraphicsSettings_Model</c> carries an FPS field; writing
/// it also resets the quality preset to "custom", otherwise the game ignores the frame rate.
/// </remarks>
public static class GraphicsSetting
{
    public const string GenshinFullscreen = "Screenmanager Is Fullscreen mode_h3981298716";

    public const string ResolutionWidth = "Screenmanager Resolution Width_h182942802";

    public const string ResolutionHeight = "Screenmanager Resolution Height_h2627697771";

    /// <summary>StarRail / ZZZ fullscreen mode: 1 is fullscreen, 3 is windowed.</summary>
    public const string FullscreenMode = "Screenmanager Fullscreen mode_h3630240806";

    public const string StarRailResolution = "GraphicsSettings_PCResolution_h431323223";

    public const string Bh3Resolution = "GENERAL_DATA_V2_ScreenSettingData_h1916288658";

    public const string GraphicsModel = "GraphicsSettings_Model_h2986158309";

    public const string GraphicsQuality = "GraphicsSettings_GraphicsQuality_h523255858";

    /// <summary>Genshin only: 1 turns HDR on for the game's own output.</summary>
    public const string GenshinHdr = "WINDOWS_HDR_ON_h3132281285";


    /// <summary>Whether this game keeps its window size in the registry at all.</summary>
    public static bool IsSupported(GameBiz biz) => biz.Game is GameBiz.hk4e or GameBiz.hkrpg or GameBiz.nap or GameBiz.bh3;


    /// <summary>The <c>HKCU</c>-relative key that holds this game's settings.</summary>
    public static string KeyPath(GameBiz biz)
    {
        string path = biz.GetGameRegistryKey();
        const string hive = @"HKEY_CURRENT_USER\";
        return path.StartsWith(hive, StringComparison.OrdinalIgnoreCase) ? path[hive.Length..] : path;
    }


    /// <summary>The stored window size, or null when the game has not written one yet.</summary>
    public static ResolutionSetting? GetResolution(WineRegistryFile file, GameBiz biz)
    {
        ArgumentNullException.ThrowIfNull(file);
        string key = KeyPath(biz);

        if (biz.Game is GameBiz.hkrpg or GameBiz.bh3)
        {
            // These two repeat the numbers inside a JSON blob; the DWORDs below are the authoritative copy,
            // but the blob is what the game shows when it starts, so it is read first.
            string name = biz.Game is GameBiz.hkrpg ? StarRailResolution : Bh3Resolution;
            if (file.GetBinary(key, name) is { } data)
            {
                string json = Encoding.UTF8.GetString(data).TrimEnd('\0');
                if (TryParseResolution(json) is { } parsed)
                {
                    return parsed with { IsFullScreen = ReadFullscreen(file, key, biz) };
                }
            }
        }

        uint width = file.GetDWord(key, ResolutionWidth) ?? 0;
        uint height = file.GetDWord(key, ResolutionHeight) ?? 0;
        if (width == 0 || height == 0)
        {
            return null;
        }

        return new ResolutionSetting((int)width, (int)height, ReadFullscreen(file, key, biz));
    }


    /// <summary>Writes the window size, keeping the rest of the game's settings untouched.</summary>
    /// <returns>False for a game that does not keep this setting in the registry.</returns>
    public static bool SetResolution(WineRegistryFile file, GameBiz biz, ResolutionSetting model)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(model);
        if (!IsSupported(biz))
        {
            return false;
        }

        string key = KeyPath(biz);
        file.SetDWord(key, ResolutionWidth, (uint)model.Width);
        file.SetDWord(key, ResolutionHeight, (uint)model.Height);

        // Fullscreen is one DWORD for Genshin (0/1) and another for the rest (1/3); writing the wrong one
        // silently changes nothing because the game reads its own name.
        file.SetDWord(key, biz.Game is GameBiz.hk4e ? GenshinFullscreen : FullscreenMode,
                      (uint)(biz.Game is GameBiz.hk4e ? (model.IsFullScreen ? 1 : 0) : (model.IsFullScreen ? 1 : 3)));

        if (biz.Game is GameBiz.hkrpg or GameBiz.bh3)
        {
            string name = biz.Game is GameBiz.hkrpg ? StarRailResolution : Bh3Resolution;
            string json = JsonSerializer.Serialize(new
            {
                width = model.Width,
                height = model.Height,
                isFullScreen = model.IsFullScreen,
            }, JsonOptions) + "\0";
            file.SetBinary(key, name, [.. Encoding.UTF8.GetBytes(json)]);
        }

        return true;
    }


    /// <summary>
    /// The frame-rate cap for StarRail, in frames per second. Null when the game has no say in it (Genshin and
    /// ZZZ take it from their graphics preset).
    /// </summary>
    public static int? GetTargetFps(WineRegistryFile file, GameBiz biz)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (biz.Game is not GameBiz.hkrpg)
        {
            return null;
        }

        if (file.GetBinary(KeyPath(biz), GraphicsModel) is not { } data)
        {
            return 60;
        }

        string json = Encoding.UTF8.GetString(data).TrimEnd('\0');
        try
        {
            return JsonNode.Parse(json)?["FPS"]?.GetValue<int>() ?? 60;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            // A blob we cannot read still means "the game has not chosen", which the default covers.
            return 60;
        }
    }


    /// <summary>
    /// Sets StarRail's frame-rate cap, creating the graphics blob when it is missing and resetting the quality
    /// preset to "custom" so the cap takes effect.
    /// </summary>
    /// <returns>False for a game whose frame rate is not settable this way.</returns>
    public static bool SetTargetFps(WineRegistryFile file, GameBiz biz, int fps)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (biz.Game is not GameBiz.hkrpg)
        {
            return false;
        }

        string key = KeyPath(biz);
        JsonObject node;
        if (file.GetBinary(key, GraphicsModel) is { } data)
        {
            string json = Encoding.UTF8.GetString(data).TrimEnd('\0');
            try
            {
                node = JsonNode.Parse(json) as JsonObject ?? new JsonObject();
            }
            catch (JsonException)
            {
                // Rewriting an unparseable blob would lose whatever it held; start from a fresh object, which
                // is what the game does anyway the first time a custom preset is chosen.
                node = new JsonObject();
            }
        }
        else
        {
            node = new JsonObject();
        }

        node["FPS"] = fps;
        file.SetDWord(key, GraphicsQuality, 0);
        file.SetBinary(key, GraphicsModel, [.. Encoding.UTF8.GetBytes(node.ToJsonString(JsonOptions) + "\0")]);
        return true;
    }


    /// <summary>Whether this game has an HDR switch of its own.</summary>
    public static bool SupportsHdr(GameBiz biz) => biz.Game is GameBiz.hk4e;


    /// <summary>Whether Genshin has HDR enabled, or null when the switch was never written.</summary>
    public static bool? GetHdr(WineRegistryFile file, GameBiz biz)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (biz.Game is not GameBiz.hk4e)
        {
            return null;
        }

        // A missing value means the game never wrote the switch, which is not the same as "off".
        return file.GetDWord(KeyPath(biz), GenshinHdr) is { } value ? value == 1 : null;
    }


    /// <summary>Flips Genshin's HDR switch. The luminance curves are a separate file and are not touched here.</summary>
    /// <returns>False for a game without that switch.</returns>
    public static bool SetHdr(WineRegistryFile file, GameBiz biz, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (biz.Game is not GameBiz.hk4e)
        {
            return false;
        }

        file.SetDWord(KeyPath(biz), GenshinHdr, enabled ? 1u : 0u);
        return true;
    }


    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        // The game writes camelCase keys; matching it keeps the blob readable to both sides.
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };


    private static bool ReadFullscreen(WineRegistryFile file, string key, GameBiz biz)
    {
        if (biz.Game is GameBiz.hk4e)
        {
            return (file.GetDWord(key, GenshinFullscreen) ?? 0) != 0;
        }

        // 3 means windowed for StarRail and ZZZ; anything else is fullscreen.
        return (file.GetDWord(key, FullscreenMode) ?? 0) != 3;
    }


    private static ResolutionSetting? TryParseResolution(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            JsonNode? node = JsonNode.Parse(json);
            int width = node?["width"]?.GetValue<int>() ?? 0;
            int height = node?["height"]?.GetValue<int>() ?? 0;
            if (width <= 0 || height <= 0)
            {
                return null;
            }

            bool fullScreen = node?["isFullScreen"]?.GetValue<bool>() ?? false;
            return new ResolutionSetting(width, height, fullScreen);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
