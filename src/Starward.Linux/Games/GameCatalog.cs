namespace Starward.Linux.Games;

/// <summary>Static metadata for a game the launcher can start.</summary>
public sealed record GameDescriptor(
    string GameId,
    string DisplayName,
    string ExecutableName,
    int OfficialChannel = 1,
    int BilibiliChannel = 14)
{
    /// <summary>Only the CN Genshin build ships a Bilibili client so far.</summary>
    public bool SupportsChannelSwitch => GameId is "hk4e_cn";

    /// <summary>Default folder name AAGL-style installs use under <c>~/Games</c>.</summary>
    public string DefaultFolderName => GameId;
}

/// <summary>
/// The games the Linux build knows how to launch.
/// </summary>
/// <remarks>
/// The executable names mirror <c>GameLauncherService.GetGameExeName</c> in the WinUI project;
/// once that helper moves into <c>Starward.Core</c> this table should fold into it.
/// </remarks>
public static class GameCatalog
{
    public static IReadOnlyList<GameDescriptor> All { get; } =
    [
        new("hk4e_cn", "原神", "YuanShen.exe"),
        new("hk4e_global", "Genshin Impact", "GenshinImpact.exe"),
        new("hkrpg_cn", "崩坏：星穹铁道", "StarRail.exe"),
        new("nap_cn", "绝区零", "ZenlessZoneZero.exe"),
        new("bh3_cn", "崩坏3", "BH3.exe"),
    ];

    public static GameDescriptor? Find(string gameId) =>
        All.FirstOrDefault(x => string.Equals(x.GameId, gameId, StringComparison.OrdinalIgnoreCase));

    public static GameDescriptor? FindByExecutable(string executableName) =>
        All.FirstOrDefault(x => string.Equals(x.ExecutableName, executableName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Guess the game from a folder name such as <c>hk4e_cn</c> or <c>Genshin Impact Game</c>.</summary>
    public static GameDescriptor? GuessFromFolder(string folderName) =>
        Find(folderName)
        ?? All.FirstOrDefault(x => folderName.Contains(x.DisplayName, StringComparison.OrdinalIgnoreCase));
}
