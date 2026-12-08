#!/usr/bin/env bash
# Retarget the Segmented control's Background setter onto Control (patch P22).
#
# CommunityToolkit.WinUI.Controls.Segmented is rebuilt by Uno's XAML generator, and the generated
# "DefaultSegmentedStyle" emits `Property = FrameworkElement.BackgroundProperty` for its Background
# setter. Uno's FrameworkElement has no such dependency property (nor does WinUI's — Background lives
# on Control/Panel/Border), so materializing the style throws
#
#   MissingMethodException: Method not found:
#   'Microsoft.UI.Xaml.DependencyProperty Microsoft.UI.Xaml.FrameworkElement.get_BackgroundProperty()'
#
# and the page that first asks for the style dies (Starward's StygianOnslaughtPage). Segmented derives
# from Control, so pointing the call at Control.BackgroundProperty is the intended target.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${SEGMENTED_VERSION:-8.2.251219}"
TFM="${SEGMENTED_TFM:-net9.0}"
LIB="$HOME/.nuget/packages/communitytoolkit.winui.controls.segmented/$VERSION/lib/$TFM/CommunityToolkit.WinUI.Controls.Segmented.dll"
PATCHER="$ROOT/tools/ilpatch/bin/Release/net11.0/ilpatch"

if [ ! -f "$LIB" ]; then
    echo "missing $LIB" >&2
    exit 1
fi

[ -x "$PATCHER" ] || dotnet build "$ROOT/tools/ilpatch/ilpatch.csproj" -c Release -v q

[ -f "$LIB.upstream" ] || cp "$LIB" "$LIB.upstream"
cp "$LIB.upstream" "$LIB"
"$PATCHER" --retarget-call "$LIB" \
    "Microsoft.UI.Xaml.FrameworkElement::get_BackgroundProperty" \
    "Microsoft.UI.Xaml.Controls.Control::get_BackgroundProperty"
# The same build also predates the move of FrameworkTemplateBuilder into Uno.UI's own namespace.
"$PATCHER" --retarget-type "$LIB" \
    "Microsoft.UI.Xaml.FrameworkTemplateBuilder" \
    "Uno.UI.FrameworkTemplateBuilder"
