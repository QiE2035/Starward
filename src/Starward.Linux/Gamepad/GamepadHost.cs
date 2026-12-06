using Starward.Linux.Data;

namespace Starward.Linux.Gamepad;

/// <summary>
/// The persisted part of the gamepad feature. Windows keeps these in Settings; here they are two KVT rows, which
/// keeps them with the rest of the app's state instead of inventing a settings file.
/// </summary>
public sealed record GamepadSettings(bool Enabled, string GuideChord, string ShareChord)
{
    public const string EnabledKey = "Gamepad.Enabled";
    public const string GuideKey = "Gamepad.GuideKeys";
    public const string ShareKey = "Gamepad.ShareKeys";

    /// <summary>The chords are the defaults from <see cref="GamepadMapping.Default"/> in their text form.</summary>
    public static GamepadSettings Default { get; } = new(true, "meta", "print");


    public GamepadMapping ToMapping() => GamepadMapping.Parse(GuideChord, ShareChord);


    public static GamepadSettings Load()
    {
        string guide = StarwardDatabase.GetValue<string>(GuideKey) ?? Default.GuideChord;
        string share = StarwardDatabase.GetValue<string>(ShareKey) ?? Default.ShareChord;
        bool enabled = StarwardDatabase.GetValue<bool?>(EnabledKey) ?? Default.Enabled;
        return new GamepadSettings(enabled, guide, share);
    }


    public void Save()
    {
        StarwardDatabase.SetValue(EnabledKey, Enabled);
        StarwardDatabase.SetValue(GuideKey, GuideChord);
        StarwardDatabase.SetValue(ShareKey, ShareChord);
    }


    /// <summary>Checks both chords and returns the first problem, so the page can refuse a bad value.</summary>
    public string? Validate()
    {
        if (!KeyCodes.TryParse(GuideChord, out _) && !string.IsNullOrWhiteSpace(GuideChord))
        {
            return $"看不懂 Guide 键的写法「{GuideChord}」，用 meta、ctrl+shift+g 这类名字。";
        }
        if (!KeyCodes.TryParse(ShareChord, out _) && !string.IsNullOrWhiteSpace(ShareChord))
        {
            return $"看不懂 Share 键的写法「{ShareChord}」。";
        }
        if (string.IsNullOrWhiteSpace(GuideChord) && string.IsNullOrWhiteSpace(ShareChord))
        {
            return "两个键都空着，就等于关掉这个功能。";
        }
        return null;
    }
}


/// <summary>
/// Owns the running reader. One device is enough: a session normally has one gamepad, and following hot-plug
/// would need udev events for a benefit nobody asked for yet.
/// </summary>
public sealed class GamepadHost
{
    private CancellationTokenSource? _cts;
    private Task? _runner;


    public string? ActiveDevice { get; private set; }

    /// <summary>Why the reader stopped, when it stopped on its own; null while it runs or when it was stopped.</summary>
    public string? LastError { get; private set; }


    public bool IsRunning => _runner is { IsCompleted: false };


    /// <summary>Starts reading <paramref name="device"/>. Returns false when the mapping ends up empty.</summary>
    public bool Start(InputDevice device, GamepadMapping mapping, IKeyboardSink keyboard)
    {
        Stop();
        if (device.EventNode is null || !mapping.AllKeys.Any())
        {
            return false;
        }
        _cts = new CancellationTokenSource();
        LastError = null;
        var service = new GamepadGuideService(keyboard, device.EventNode);
        _runner = Task.Run(() => service.RunAsync(mapping, _cts.Token));
        // A device can disappear (a virtual one is torn down with its owner); the failure belongs in the page,
        // not in an unobserved task exception.
        _ = _runner.ContinueWith(task =>
        {
            if (task.Exception?.GetBaseException() is { } error)
            {
                LastError = error.Message;
            }
        }, TaskScheduler.Default);
        ActiveDevice = device.Name;
        return true;
    }


    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _runner = null;
        ActiveDevice = null;
        LastError = null;
    }
}
