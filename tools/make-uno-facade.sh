#!/usr/bin/env bash
# Regenerate the Uno.dll type-forwarding facade the CommunityToolkit packages were built against.
#
# The Toolkit 8.2 net9.0 flavour and the Behaviors package reference an assembly named "Uno"; Uno 7 no
# longer ships one, so every .Dispatcher / DependencyObject use fails with CS0012 unless a facade with
# type forwarders is present. forwarders keep type identity, so the Toolkit still binds to Uno.UI's types.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNO_VERSION="${UNO_VERSION:-7.0.65}"
WINUI="$HOME/.nuget/packages/uno.winui/$UNO_VERSION/lib/net11.0"
WINRT="$HOME/.nuget/packages/uno.winrt/$UNO_VERSION/lib/net11.0"
OUT="$ROOT/src/Starward.LinuxApp/facade/Uno.dll"
PATCHER="$ROOT/tools/mkfacade/bin/Release/net11.0/mkfacade"

[ -x "$PATCHER" ] || dotnet build "$ROOT/tools/mkfacade/mkfacade.csproj" -c Release -v q

mkdir -p "$(dirname "$OUT")"
"$PATCHER" "$OUT" \
	"$WINUI/Uno.UI.dll" \
	"$WINRT/Uno.WinRT.dll" \
	"$WINRT/Uno.UI.Dispatching.dll" \
	"$WINUI/Uno.Xaml.dll" \
	"$WINUI/Uno.UI.Composition.dll" \
	"$WINUI/Uno.UI.Composition.Managed.dll"
