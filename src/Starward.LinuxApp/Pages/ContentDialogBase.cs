using Microsoft.UI.Xaml.Controls;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Base class for dialogs.
/// </summary>
/// <remarks>
/// The Windows version sets a consistent default button layout and makes the dialog size to its
/// content. Uno's <see cref="ContentDialog"/> already does the second part, so this class only pins
/// the button set: one primary action, one cancel action, no secondary action.
/// </remarks>
public abstract class ContentDialogBase : ContentDialog
{
    protected ContentDialogBase()
    {
        DefaultButton = ContentDialogButton.Primary;
    }
}
