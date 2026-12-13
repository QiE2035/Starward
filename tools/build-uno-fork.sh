#!/usr/bin/env bash
# Builds the patched Uno (fork at ~/projects/github/uno) and drops the two changed
# assemblies where the app picks them up. The patch itself lives in
# docs/linux-port/uno-patches/, and docs/linux-port/patches.md explains each entry.
#
#   tools/build-uno-fork.sh            # build + copy into the app output folder
#   tools/build-uno-fork.sh --package  # also refresh ~/.nuget/packages/uno.winui/... (keeps .upstream)
set -euo pipefail

FORK=${UNO_FORK:-$HOME/projects/github/uno}
APP=src/Starward/bin/Debug/net11.0-desktop
UNO_PKG=$HOME/.nuget/packages/uno.winui/7.0.65/lib/net11.0
WEBVIEW_PKG=$HOME/.nuget/packages/uno.winui.webview.x11/7.0.65/lib/net11.0
WINRT_PKG=$HOME/.nuget/packages/uno.winrt/7.0.65/lib/net11.0
X11_PKG=$HOME/.nuget/packages/uno.winui.runtime.x11/7.0.65/lib/net11.0
DRAWING_PKG=$HOME/.nuget/packages/uno.winui/7.0.65/lib/net11.0
COMPOSITION_SKIA_PKG=$HOME/.nuget/packages/uno.winui.composition.skia/7.0.65/lib/net11.0
GRAPHICS2DSK_PKG=$HOME/.nuget/packages/uno.winui.graphics2dsk/7.0.65/lib/net11.0

[[ -d $FORK/src/AddIns/Uno.UI.WebView.X11 ]] || { echo "no fork at $FORK (set UNO_FORK)" >&2; exit 1; }

dotnet build "$FORK/src/Uno.UI/Uno.UI.csproj" -f net11.0 -c Debug -v q --nologo
dotnet build "$FORK/src/Uno.WinRT/Uno.WinRT.Generic.csproj" -f net11.0 -c Debug -v q --nologo
# The X11 WebView provider is its own assembly (package uno.winui.webview.x11). It is built in Release because
# that is the configuration this fork has been verified in on the device; the earlier "a locally built copy paints
# nothing" note was wrong — see patches.md P29 and status.md F47.
dotnet build "$FORK/src/AddIns/Uno.UI.WebView.X11/Uno.UI.WebView.X11.csproj" -f net11.0 -c Release -v q --nologo
dotnet build "$FORK/src/Uno.UI.Composition/Uno.UI.Composition.csproj" -f net11.0 -c Debug -v q --nologo
# The X11 backend is its own assembly (package uno.winui.runtime.x11), so pointer/host changes live here.
dotnet build "$FORK/src/Uno.UI.Runtime.X11/Uno.UI.Runtime.X11.csproj" -f net11.0 -c Debug -v q --nologo
# The Skia drawing backend and the SKCanvasElement authoring API are their own assemblies: the graphics context
# hand-off for GPU textures lives in both, and a half-patched pair throws at run time.
dotnet build "$FORK/src/Uno.UI.Composition.Drawing/Uno.UI.Composition.Drawing.csproj" -f net11.0 -c Debug -v q --nologo
dotnet build "$FORK/src/Uno.UI.Composition.Skia/Uno.UI.Composition.Skia.csproj" -f net11.0 -c Debug -v q --nologo
dotnet build "$FORK/src/AddIns/Uno.WinUI.Graphics2DSK/Uno.WinUI.Graphics2DSK.Crossruntime.csproj" -f net11.0 -c Debug -v q --nologo
# The XAML generator ships as an analyzer inside the uno.winui package, so it is not part of Uno.UI.dll
# and has to be built and installed separately.
dotnet build "$FORK/src/SourceGenerators/Uno.UI.SourceGenerators/Uno.UI.SourceGenerators.csproj" -f netstandard2.0 -c Debug -v q --nologo

UNO_DLL=$FORK/src/Uno.UI/bin/Uno.UI/Debug/net11.0/Uno.UI.dll
WINRT_DLL=$FORK/src/Uno.WinRT/bin/Uno.WinRT.Generic/Debug/net11.0/Uno.WinRT.dll
WEBVIEW_DLL=$FORK/src/AddIns/Uno.UI.WebView.X11/bin/Uno.UI.WebView.X11/Release/net11.0/Uno.UI.WebView.X11.dll
COMPOSITION_DLL=$FORK/src/Uno.UI.Composition/bin/Uno.UI.Composition/Debug/net11.0/Uno.UI.Composition.dll
X11_DLL=$FORK/src/Uno.UI.Runtime.X11/bin/Debug/net11.0/Uno.UI.Runtime.X11.dll
GENERATOR_DLL=$FORK/src/SourceGenerators/Uno.UI.SourceGenerators/bin/Debug/netstandard2.0/Uno.UI.SourceGenerators.dll
DRAWING_DLL=$FORK/src/Uno.UI.Composition.Drawing/bin/Uno.UI.Composition.Drawing/Debug/net11.0/Uno.UI.Composition.Drawing.dll
COMPOSITION_SKIA_DLL=$FORK/src/Uno.UI.Composition.Skia/bin/Uno.UI.Composition.Skia/Debug/net11.0/Uno.UI.Composition.Skia.dll
GRAPHICS2DSK_DLL=$FORK/src/AddIns/Uno.WinUI.Graphics2DSK/bin/Uno.WinUI.Graphics2DSK.Crossruntime/Debug/net11.0/Uno.WinUI.Graphics2DSK.dll
GENERATOR_PKG=$HOME/.nuget/packages/uno.winui/7.0.65/analyzers/dotnet/cs
WINRT_RUNTIME=$HOME/.nuget/packages/uno.winrt/7.0.65/uno-runtime/net11.0/generic/Uno.WinRT.dll

cp "$UNO_DLL" "$APP/"
cp "$WINRT_DLL" "$APP/"
cp "$WEBVIEW_DLL" "$APP/"
cp "$COMPOSITION_DLL" "$APP/"
cp "$X11_DLL" "$APP/"
cp "$DRAWING_DLL" "$APP/"
cp "$COMPOSITION_SKIA_DLL" "$APP/"
cp "$GRAPHICS2DSK_DLL" "$APP/"

if [[ ${1:-} == --package ]]; then
  for path in "$UNO_PKG/Uno.UI.dll" "$WINRT_PKG/Uno.WinRT.dll" "$UNO_PKG/Uno.UI.Composition.dll"; do
    [[ -f $path.upstream ]] || cp "$path" "$path.upstream"
  done
  cp "$UNO_DLL" "$UNO_PKG/Uno.UI.dll"
  cp "$WINRT_DLL" "$WINRT_PKG/Uno.WinRT.dll"
  # The runtime asset (what ResolveRuntimePackAssets copies into an app's bin) lives in uno-runtime/,
  # not lib/ — patching only lib/ silently does nothing at run time.
  if [[ -f $WINRT_RUNTIME ]]; then
    [[ -f $WINRT_RUNTIME.upstream ]] || cp "$WINRT_RUNTIME" "$WINRT_RUNTIME.upstream"
    cp "$WINRT_DLL" "$WINRT_RUNTIME"
  fi
  [[ -f $WEBVIEW_PKG/Uno.UI.WebView.X11.dll.upstream ]] || cp "$WEBVIEW_PKG/Uno.UI.WebView.X11.dll" "$WEBVIEW_PKG/Uno.UI.WebView.X11.dll.upstream"
  cp "$WEBVIEW_DLL" "$WEBVIEW_PKG/Uno.UI.WebView.X11.dll"
  cp "$COMPOSITION_DLL" "$UNO_PKG/Uno.UI.Composition.dll"
  [[ -f $DRAWING_PKG/Uno.UI.Composition.Drawing.dll.upstream ]] || cp "$DRAWING_PKG/Uno.UI.Composition.Drawing.dll" "$DRAWING_PKG/Uno.UI.Composition.Drawing.dll.upstream"
  cp "$DRAWING_DLL" "$DRAWING_PKG/Uno.UI.Composition.Drawing.dll"
  [[ -f $COMPOSITION_SKIA_PKG/Uno.UI.Composition.Skia.dll.upstream ]] || cp "$COMPOSITION_SKIA_PKG/Uno.UI.Composition.Skia.dll" "$COMPOSITION_SKIA_PKG/Uno.UI.Composition.Skia.dll.upstream"
  cp "$COMPOSITION_SKIA_DLL" "$COMPOSITION_SKIA_PKG/Uno.UI.Composition.Skia.dll"
  [[ -f $GRAPHICS2DSK_PKG/Uno.WinUI.Graphics2DSK.dll.upstream ]] || cp "$GRAPHICS2DSK_PKG/Uno.WinUI.Graphics2DSK.dll" "$GRAPHICS2DSK_PKG/Uno.WinUI.Graphics2DSK.dll.upstream"
  cp "$GRAPHICS2DSK_DLL" "$GRAPHICS2DSK_PKG/Uno.WinUI.Graphics2DSK.dll"
  [[ -f $X11_PKG/Uno.UI.Runtime.X11.dll.upstream ]] || cp "$X11_PKG/Uno.UI.Runtime.X11.dll" "$X11_PKG/Uno.UI.Runtime.X11.dll.upstream"
  cp "$X11_DLL" "$X11_PKG/Uno.UI.Runtime.X11.dll"
  [[ -f $GENERATOR_PKG/Uno.UI.SourceGenerators.dll.upstream ]] || cp "$GENERATOR_PKG/Uno.UI.SourceGenerators.dll" "$GENERATOR_PKG/Uno.UI.SourceGenerators.dll.upstream"
  cp "$GENERATOR_DLL" "$GENERATOR_PKG/Uno.UI.SourceGenerators.dll"
  echo "refreshed the nuget package copies (originals kept as *.upstream)"
fi

echo "copied into $APP"
