using System;
using System.Threading;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Ui;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Base class for pages that are scoped to one game.
/// </summary>
/// <remarks>
/// Mirrors <c>Starward/Features/PageBase.cs</c>: the navigation parameter carries the game, and the
/// page gets a cancellation token that fires when it is unloaded. Two differences, both deliberate:
/// the game context is resolved by <see cref="PageNavigation"/> so a plain store id or <c>GameBiz</c>
/// string also works, and <see cref="OnNavigatedTo"/> never throws on an unknown parameter because a
/// page that refuses to render is worse than a page with no game.
/// </remarks>
public abstract class PageBase : Page
{
    private readonly CancellationTokenSource _unloadCancellation = new();

    protected PageBase()
    {
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    /// <summary>The game this page was navigated for, or null when it is not game scoped.</summary>
    public GameId? CurrentGameId { get; private set; }

    /// <summary>Short form of <see cref="CurrentGameId"/>; <c>default</c> when there is no game.</summary>
    public GameBiz CurrentGameBiz { get; private set; }

    /// <summary>True when a game was passed in.</summary>
    public bool HasGame => CurrentGameId is not null;

    /// <summary>Cancelled when the page is unloaded.</summary>
    protected CancellationToken UnloadCancellationToken => _unloadCancellation.Token;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        var context = PageNavigation.Resolve(e.Parameter);
        CurrentGameId = context.GameId;
        CurrentGameBiz = context.Biz;
    }

    private void OnPageLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => OnLoaded();

    private void OnPageUnloaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        _unloadCancellation.Cancel();
        OnUnloaded();
    }

    /// <summary>Called after the page is loaded; async work should observe <see cref="UnloadCancellationToken"/>.</summary>
    protected virtual void OnLoaded()
    {
    }

    /// <summary>Called after the page is unloaded; the cancellation token has already fired.</summary>
    protected virtual void OnUnloaded()
    {
    }
}
