#!/usr/bin/env bash
# patch-uno-matrix5x4.sh — make Win2D's Matrix5x4 reachable in the packaged Uno.UI.Composition.
#
# Responsible for: flipping Matrix5x4 (and its members) from internal to public in the
#                  uno.winui package assembly, and keeping the original next to it.
# Not responsible for: building Uno from source — that path produces assemblies whose
#                  AssemblyRef points at the facade name "Uno", which the app build cannot resolve.
# Update when: the Uno version in Directory.Packages.props changes.
set -euo pipefail

UNO_VERSION=${UNO_VERSION:-7.0.65}
PKG="$HOME/.nuget/packages/uno.winui/$UNO_VERSION/lib/net11.0"
DLL="$PKG/Uno.UI.Composition.dll"
ROOT=$(cd "$(dirname "$0")" && pwd)
PATCHER=${PATCHER:-$ROOT/ilpatch/bin/Release/net11.0/ilpatch}

[ -f "$DLL" ] || { echo "missing $DLL" >&2; exit 1; }
[ -f "$PATCHER" ] || { echo "missing IL patcher $PATCHER (see docs/linux-port/patches.md P13)" >&2; exit 1; }

[ -f "$DLL.upstream" ] || cp "$DLL" "$DLL.upstream"
cp "$DLL.upstream" "$DLL"
"$PATCHER" "$DLL" Microsoft.Graphics.Canvas.Effects.Matrix5x4
echo "patched $DLL"
