#!/usr/bin/env bash
# Rebase Uno's Microsoft.Xaml.Interactivity behaviours onto DependencyObject (patch P15).
#
# Uno's build of the behaviours derives Behaviour/Trigger/actions from System.Object, but its XAML
# generator fills DependencyObjectCollection<DependencyObject> with them, so every x:Bind behaviour
# fails to compile. Windows' own build derives them from DependencyObject; this patch restores that.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${INTERACTIVITY_VERSION:-3.0.3}"
LIB="$HOME/.nuget/packages/uno.microsoft.xaml.behaviors.interactivity.winui/$VERSION/lib/net8.0/Microsoft.Xaml.Interactivity.dll"
PATCHER="$ROOT/tools/ilpatch/bin/Release/net11.0/ilpatch"

[ -x "$PATCHER" ] || dotnet build "$ROOT/tools/ilpatch/ilpatch.csproj" -c Release -v q

[ -f "$LIB.upstream" ] || cp "$LIB" "$LIB.upstream"
cp "$LIB.upstream" "$LIB"
"$PATCHER" --rebase-behaviors "$LIB"
