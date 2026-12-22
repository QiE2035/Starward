using Starward.Linux.Data;

namespace Starward.Linux.Settings;

/// <summary>What the launcher does when the main window is closed.</summary>
public enum CloseWindowOption
{
    /// <summary>Quit the process.</summary>
    Exit = 0,

    /// <summary>Hide the window and keep running; only offered when a tray item exists.</summary>
    MinimizeToTray = 1,
}

/// <summary>
/// The handful of launcher-wide preferences that the Linux build actually consumes.
/// </summary>
/// <remarks>
/// <para>
/// The Windows build keeps everything in <c>AppConfig</c> backed by its own settings file. Here the
/// values live in the shared <c>KVT</c> table so they survive restarts without a second store and
/// can be read from a unit test through <see cref="StarwardDatabase"/>. Keys are namespaced under
/// <c>Settings.</c> — never reuse an upstream key name, because upstream values are typed per key and
/// a mismatch shows up as a silent default.
/// </para>
/// <para>
/// Only settings the Linux build reads are declared here. A preference that nothing consumes is
/// worse than a missing one: it looks configured while the launcher ignores it.
/// </para>
/// </remarks>
public sealed class AppSettings
{
    private const string CloseWindowKey = "Settings.CloseWindowOption";
    private const string DayStartHourKey = "Settings.PlayTimeDayStartHour";
    private const string ScreenshotFolderKey = "Settings.ScreenshotFolder";
    private const string DefaultRuntimeIdKey = "Settings.DefaultRuntimeId";
    private const string EnableMangoHudKey = "Settings.EnableMangoHud";
    private const string EnableProtonLogKey = "Settings.EnableProtonLog";
    private const string DxvkSourceKey = "Settings.ComponentSource.Dxvk";
    private const string Vkd3dSourceKey = "Settings.ComponentSource.Vkd3d";
    private const string ProtonSourceKey = "Settings.RunnerSource.Proton";
    private const string DxvkVersionKey = "Settings.ComponentVersion.Dxvk";
    private const string Vkd3dVersionKey = "Settings.ComponentVersion.Vkd3d";

    public const string DefaultDxvkSource = "doitsujin/dxvk";
    public const string DefaultVkd3dSource = "HansKristian-Work/vkd3d-proton";
    public const string DefaultProtonSource = "GloriousEggroll/proton-ge-custom";

    /// <summary>miHoYo resets daily counters at 04:00 local time.</summary>
    private const int DefaultDayStartHour = 4;

    /// <summary>
    /// Hour of day the play day starts at, 0-23; 4 is the default because miHoYo's own daily
    /// counters roll over at 04:00, so the launcher's charts should agree.
    /// </summary>
    public int PlayTimeDayStartHour
    {
        get
        {
            int hour = StarwardDatabase.GetValue(DayStartHourKey, DefaultDayStartHour);
            return hour is >= 0 and <= 23 ? hour : DefaultDayStartHour;
        }
        set
        {
            if (value is < 0 or > 23)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "小时必须在 0 到 23 之间。");
            }
            StarwardDatabase.SetValue(DayStartHourKey, value);
        }
    }

    /// <summary>Close behaviour; <see cref="CloseWindowOption.MinimizeToTray"/> needs a tray host.</summary>
    public CloseWindowOption CloseWindow
    {
        get
        {
            int value = StarwardDatabase.GetValue(CloseWindowKey, (int)CloseWindowOption.Exit);
            return value == (int)CloseWindowOption.MinimizeToTray
                ? CloseWindowOption.MinimizeToTray
                : CloseWindowOption.Exit;
        }
        set => StarwardDatabase.SetValue(CloseWindowKey, (int)value);
    }

    /// <summary>
    /// Where <c>ScreenshotService</c> files fresh captures; empty means
    /// <c>$XDG_PICTURES_DIR/Starward</c>.
    /// </summary>
    public string? ScreenshotFolder
    {
        get
        {
            string? value = StarwardDatabase.GetValue<string>(ScreenshotFolderKey);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        set => StarwardDatabase.SetValue(ScreenshotFolderKey, value?.Trim());
    }

    /// <summary>
    /// Preferred Proton runtime id; null or empty means "use the first usable runtime".
    /// A stale id is ignored by the launch path and reported on the runtime page instead of
    /// being silently rewritten.
    /// </summary>
    public string? DefaultRuntimeId
    {
        get
        {
            string? value = StarwardDatabase.GetValue<string>(DefaultRuntimeIdKey);
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                StarwardDatabase.DeleteValue(DefaultRuntimeIdKey);
            }
            else
            {
                StarwardDatabase.SetValue(DefaultRuntimeIdKey, value.Trim());
            }
        }
    }

    /// <summary>Forward MANGOHUD to the game when the host MangoHud Vulkan layer exists.</summary>
    public bool EnableMangoHud
    {
        get => StarwardDatabase.GetValue(EnableMangoHudKey, false);
        set => StarwardDatabase.SetValue(EnableMangoHudKey, value);
    }

    /// <summary>Ask Proton to write its <c>PROTON_LOG</c> into the prefix log directory.</summary>
    public bool EnableProtonLog
    {
        get => StarwardDatabase.GetValue(EnableProtonLogKey, false);
        set => StarwardDatabase.SetValue(EnableProtonLogKey, value);
    }

    /// <summary>GitHub repository ("owner/repo") used to obtain DXVK releases.</summary>
    public string DxvkSource
    {
        get => ReadSource(DxvkSourceKey, DefaultDxvkSource);
        set => StarwardDatabase.SetValue(DxvkSourceKey, value?.Trim());
    }

    /// <summary>GitHub repository used to obtain VKD3D-Proton releases.</summary>
    public string Vkd3dSource
    {
        get => ReadSource(Vkd3dSourceKey, DefaultVkd3dSource);
        set => StarwardDatabase.SetValue(Vkd3dSourceKey, value?.Trim());
    }

    /// <summary>GitHub repository used to obtain Proton runner releases.</summary>
    public string ProtonSource
    {
        get => ReadSource(ProtonSourceKey, DefaultProtonSource);
        set => StarwardDatabase.SetValue(ProtonSourceKey, value?.Trim());
    }

    /// <summary>Selected DXVK version for fallback runners; null disables the component.</summary>
    public string? DxvkVersion
    {
        get => ReadOptional(DxvkVersionKey);
        set => WriteOptional(DxvkVersionKey, value);
    }

    /// <summary>Selected VKD3D-Proton version for fallback runners; null disables the component.</summary>
    public string? Vkd3dVersion
    {
        get => ReadOptional(Vkd3dVersionKey);
        set => WriteOptional(Vkd3dVersionKey, value);
    }

    private static string ReadSource(string key, string fallback)
    {
        string? value = StarwardDatabase.GetValue<string>(key);
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static string? ReadOptional(string key)
    {
        string? value = StarwardDatabase.GetValue<string>(key);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static void WriteOptional(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            StarwardDatabase.DeleteValue(key);
        }
        else
        {
            StarwardDatabase.SetValue(key, value.Trim());
        }
    }
}
