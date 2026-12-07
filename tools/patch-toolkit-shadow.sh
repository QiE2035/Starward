#!/usr/bin/env bash
# Rebases CommunityToolkit.WinUI's shadow types onto DependencyObject.
#
# The toolkit's net9.0 build derives AttachedShadowBase from System.Object, while WinUI derives it
# from DependencyObject; Uno's XAML generator then cannot place an AttachedDropShadow where a
# DependencyObject is expected. This patches the installed package in place and keeps a backup.
set -euo pipefail

VERSION="${TOOLKIT_VERSION:-8.2.251219}"
PKG="$HOME/.nuget/packages/communitytoolkit.winui.extensions/$VERSION/lib/net9.0"
DLL="$PKG/CommunityToolkit.WinUI.Extensions.dll"
BIN="$(cd "$(dirname "$0")/.." && pwd)/src/Starward.LinuxApp/bin/Debug/net11.0-desktop"

[[ -f "$DLL" ]] || { echo "missing $DLL" >&2; exit 1; }
[[ -f "$DLL.upstream" ]] || cp "$DLL" "$DLL.upstream"
cp "$DLL.upstream" "$DLL"

dotnet run --project "$(dirname "$0")/ilpatch/ilpatch.csproj" -- \
  --rebase-type "$DLL" \
  "CommunityToolkit.WinUI.AttachedShadowBase,CommunityToolkit.WinUI.AttachedDropShadow" \
  "$BIN"
