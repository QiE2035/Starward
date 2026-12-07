// Compatibility shim: Uno 6 kept the toolkit's XAML resources in Uno.UI.Toolkit.
//
// Responsible for: the three static entry points that CommunityToolkit.WinUI.* (built against
//                  Uno 6) calls during its own GlobalStaticResources initialization.
// Not responsible for: the resources themselves; they live in Uno.Toolkit.UI.GlobalStaticResources.
// Update when: CommunityToolkit.WinUI.* ships Uno 7 builds that reference the new home directly.

namespace Uno.UI.Toolkit;

/// <summary>
/// Forwards to <see cref="Uno.Toolkit.UI.GlobalStaticResources"/> under the assembly name Uno 6 used.
/// </summary>
public static class GlobalStaticResources
{
	/// <summary>Initializes the toolkit resources.</summary>
	public static void Initialize() => Uno.Toolkit.UI.GlobalStaticResources.Initialize();

	/// <summary>Registers the toolkit's default styles.</summary>
	public static void RegisterDefaultStyles() => Uno.Toolkit.UI.GlobalStaticResources.RegisterDefaultStyles();

	/// <summary>Registers the toolkit's resource dictionaries by source.</summary>
	public static void RegisterResourceDictionariesBySource()
		=> Uno.Toolkit.UI.GlobalStaticResources.RegisterResourceDictionariesBySource();
}
