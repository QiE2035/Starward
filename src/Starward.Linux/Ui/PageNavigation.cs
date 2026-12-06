using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.Ui;

/// <summary>The game a page was navigated for.</summary>
public sealed record GameNavigationContext(GameId? GameId, GameBiz Biz, string? GameIdKey)
{
    public static GameNavigationContext Empty { get; } = new(null, default, null);
}

/// <summary>
/// Turns whatever a navigation frame passes as its parameter into a game context.
/// </summary>
/// <remarks>
/// The Windows <c>PageBase.OnNavigatedTo</c> accepts a <c>GameId</c> or a <c>GameBiz</c>; on Linux the
/// sidebar also passes plain strings (the store id), so all three are accepted here. Anything else
/// leaves the context empty instead of throwing: a page must still render.
/// </remarks>
public static class PageNavigation
{
    public static GameNavigationContext Resolve(object? parameter) => parameter switch
    {
        GameId id => new GameNavigationContext(id, id.GameBiz, id.Id),
        GameBiz biz => new GameNavigationContext(GameId.FromGameBiz(biz), biz, null),
        string text when !string.IsNullOrWhiteSpace(text) => FromString(text),
        _ => GameNavigationContext.Empty,
    };

    /// <remarks>
    /// A store id and a <c>GameBiz</c> value are the same string for every game we ship
    /// (<c>hk4e_cn</c> and friends), so parsing the <c>GameBiz</c> is enough; unknown text yields an
    /// empty context rather than an exception.
    /// </remarks>
    private static GameNavigationContext FromString(string text)
    {
        if (GameBiz.TryParse(text, out var biz))
        {
            return new GameNavigationContext(GameId.FromGameBiz(biz), biz, null);
        }

        return new GameNavigationContext(null, default, text);
    }
}
