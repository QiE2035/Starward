// WidgetProvidersShim: the Microsoft.Windows.Widgets.Providers surface, without a widget host.
//
// Responsible for: letting upstream's widget provider classes compile and run their data path on
//                  Linux — the provider interface, contexts, update requests and the manager entry
//                  point all exist with the same shapes.
// Not responsible for: showing widgets. No desktop environment starts a widget provider process
//                      here, so GetWidgetInfos() stays empty and updates are dropped.
// Update when: upstream starts using widget APIs that are not mirrored here.

using System;
using System.Collections.Generic;

namespace Microsoft.Windows.Widgets.Providers;

public enum WidgetSize
{
    Small,
    Medium,
    Large,
}

public sealed class WidgetContext
{
    public string Id { get; init; } = "";

    public string DefinitionId { get; init; } = "";

    public WidgetSize Size { get; init; }
}

public sealed class WidgetActionInvokedArgs
{
    public WidgetContext WidgetContext { get; init; } = new();

    public string Verb { get; init; } = "";

    public string Data { get; init; } = "";
}

public sealed class WidgetContextChangedArgs
{
    public WidgetContext WidgetContext { get; init; } = new();
}

public sealed class WidgetDeletedArgs
{
    public WidgetContext WidgetContext { get; init; } = new();
}

public sealed class WidgetInfo
{
    public WidgetContext WidgetContext { get; init; } = new();

    /// <summary>Opaque state the provider stored for this widget instance.</summary>
    public string? CustomState { get; init; }
}

public sealed class WidgetUpdateRequestOptions
{
    public WidgetUpdateRequestOptions(string widgetId) => WidgetId = widgetId;

    public string WidgetId { get; }

    public string? Template { get; set; }

    public string? Data { get; set; }

    public string? CustomState { get; set; }

    /// <summary>Marks the update as placeholder content while the real card is being prepared.</summary>
    public bool IsPlaceholderContent { get; set; }
}

public interface IWidgetProvider
{
    void CreateWidget(WidgetContext widgetContext);

    void DeleteWidget(string widgetId, string customState);

    void Activate(WidgetContext widgetContext);

    void Deactivate(string widgetId);

    void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs);

    void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs);
}

/// <summary>Manager singleton; there is no host, so it reports nothing and drops updates.</summary>
public sealed class WidgetManager
{
    private static readonly WidgetManager Instance = new();

    public static WidgetManager GetDefault() => Instance;

    /// <summary>
    /// Windows returns a materialised array; upstream calls <c>.Length</c> on it, so the shape has to match.
    /// </summary>
    public WidgetInfo[] GetWidgetInfos() => [];

    public void UpdateWidget(WidgetUpdateRequestOptions options) { }

    public void DeleteWidget(string widgetId) { }
}
