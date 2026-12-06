using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.Games;

/// <summary>A feature page that can appear in the sidebar for a game.</summary>
public enum GamePage
{
    Launcher,
    Screenshot,
    GachaLog,
    GameRecord,
    SelfQuery,
    GenshinBeyondGacha,
}

/// <summary>Which feature pages a game supports, and its optional extras.</summary>
/// <remarks>
/// Mirrors <c>Starward/Features/GameFeatureConfig.cs</c>: the upstream table is written against
/// WinUI page types via <c>nameof</c>, which this project cannot reference, so the same matrix is
/// expressed with <see cref="GamePage"/>. <c>GameFeatureCatalogTests</c> pins the matrix so a drift
/// from upstream shows up as a test failure rather than as a missing sidebar entry at runtime.
/// </remarks>
public sealed record GameFeatureConfig(
    IReadOnlyList<GamePage> SupportedPages,
    bool InGameNoticesWindow = false,
    bool SupportCloudGame = false,
    bool SupportDailyNote = false)
{
    public static GameFeatureConfig None { get; } = new([]);
}

public static class GameFeatureCatalog
{
    private static readonly GameFeatureConfig LauncherOnly = new([GamePage.Launcher]);

    private static GameFeatureConfig Full(bool cloudGame, bool beyondGacha) => new(
        SupportedPages: beyondGacha
            ?
            [
                GamePage.Launcher, GamePage.Screenshot, GamePage.GachaLog,
                GamePage.GameRecord, GamePage.SelfQuery, GamePage.GenshinBeyondGacha,
            ]
            :
            [
                GamePage.Launcher, GamePage.Screenshot, GamePage.GachaLog,
                GamePage.GameRecord, GamePage.SelfQuery,
            ],
        InGameNoticesWindow: true,
        SupportCloudGame: cloudGame,
        SupportDailyNote: true);

    /// <remarks>
    /// The switch is on the <c>GameBiz</c> value, not on <see cref="GameId.Id"/>: the latter is the
    /// store id (<c>1Z8W5NHUQb</c> for Genshin CN), which is what the upstream table happens to key on
    /// but which is opaque and differs per region build for the same game.
    /// </remarks>
    public static GameFeatureConfig For(GameId? gameId)
    {
        if (gameId is null)
        {
            return GameFeatureConfig.None;
        }

        return gameId.GameBiz.Value switch
        {
            GameBiz.bh3_cn or GameBiz.bh3_global or GameBiz.bh3_jp or GameBiz.bh3_kr
                or GameBiz.bh3_os or GameBiz.bh3_asia
                => new GameFeatureConfig(
                    [GamePage.Launcher, GamePage.Screenshot, GamePage.GameRecord],
                    InGameNoticesWindow: true,
                    SupportDailyNote: true),

            GameBiz.hk4e_cn or GameBiz.hk4e_global => Full(cloudGame: true, beyondGacha: true),
            GameBiz.hk4e_bilibili => Full(cloudGame: false, beyondGacha: true),
            GameBiz.hkrpg_cn or GameBiz.hkrpg_global or GameBiz.hkrpg_bilibili
                => Full(cloudGame: false, beyondGacha: false),
            GameBiz.nap_cn => Full(cloudGame: true, beyondGacha: false),
            GameBiz.nap_global or GameBiz.nap_bilibili => Full(cloudGame: false, beyondGacha: false),

            GameBiz.hyg_cn or GameBiz.hyg_global => new GameFeatureConfig(
                [GamePage.Launcher, GamePage.Screenshot]),

            _ => LauncherOnly,
        };
    }
}
