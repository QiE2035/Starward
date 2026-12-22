# Third-Party Libraries

During the development of this project, we have benefited from several outstanding open-source projects. We would like to express our sincere gratitude to the developers and communities behind these projects! This page covers both the upstream Windows application and the Linux port in this repository.

## Upstream Windows application

- [Community Toolkit](https://github.com/CommunityToolkit)
- [Dapper](https://github.com/DapperLib/Dapper)
- [GitHub Markdown CSS](https://github.com/sindresorhus/github-markdown-css)
- [grpc-dotnet](https://github.com/grpc/grpc-dotnet)
- [HDiffPatch](https://github.com/sisong/HDiffPatch)
- [H.NotifyIcon](https://github.com/HavenDV/H.NotifyIcon)
- [MiniExcel](https://github.com/mini-software/MiniExcel)
- [Polly](https://github.com/App-vNext/Polly)
- [Serilog](https://github.com/serilog/serilog)
- [SharpSevenZip](https://github.com/JeremyAnsel/SharpSevenZip)
- [Vanara PInvoke](https://github.com/dahall/Vanara)
- [WindowsAppSDK](https://github.com/microsoft/WindowsAppSDK)
- [ZstdSharp](https://github.com/oleg-st/ZstdSharp)

## Linux port: build and runtime dependencies

Versions below are taken from `global.json`, `src/*/*.csproj`, `tests/Starward.Tests/Starward.Tests.csproj`, `forks.lock.json`, and the `packaging/aur/` PKGBUILDs (as of 2026-12-22). The application targets `net11.0-desktop` with .NET SDK **11.0.100** (pinned by `global.json`).

### Forked packages (in-repo feed)

Fork dependencies are consumed from the in-repo NuGet feed `artifacts/forks-feed`, not from nuget.org or `~/.nuget/packages`. `forks.lock.json` pins each fork's repository, branch, commit, and the sha256 of its release `.nupkg` files; `tools/forks.sh sync` copies those packages into `artifacts/forks-feed` (and `tools/forks.sh verify` checks them). The root `nuget.config` selects the feed through `packageSourceMapping`.

| Package | Version | Fork repository / branch |
|---|---|---|
| `Uno.WinUI`, `Uno.WinRT`, `Uno.WinUI.Runtime.X11`, `Uno.WinUI.WebView.X11`, `Uno.WinUI.Composition.Skia`, `Uno.WinUI.Graphics2DSK` | 7.0.65 | [QiE2035/uno](https://github.com/QiE2035/uno), branch `linux-fixes` |
| `CommunityToolkit.WinUI.Animations`, `.Behaviors`, `.Controls.Primitives`, `.Controls.Segmented`, `.Helpers`, `.Extensions` | 8.2.251219 | [QiE2035/Windows](https://github.com/QiE2035/Windows), branch `linux-fixes` (tooling submodule: [QiE2035/Tooling-Windows-Submodule](https://github.com/QiE2035/Tooling-Windows-Submodule)) |

### Managed NuGet packages (from nuget.org unless noted)

| Package | Version |
|---|---|
| `Uno.Sdk` (MSBuild SDK, declared in `global.json`) | 7.0.22 |
| `CommunityToolkit.Mvvm` | 8.4.2 |
| `CommunityToolkit.HighPerformance` | 8.4.2 |
| `SkiaSharp`, `SkiaSharp.NativeAssets.Linux` | 4.156.0 |
| `Tmds.DBus.Protocol` | 0.95.2 |
| `Silk.NET.SDL` | 2.21.0 |
| `LibVLCSharp` | 3.9.7.1 |
| `Dapper` | 2.1.100 |
| `Microsoft.Data.Sqlite` | 11.0.1 |
| `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Http`, `Microsoft.Extensions.Logging` | 11.0.1 |
| `NuGet.Versioning` | 6.14.0 |
| `ZiggyCreatures.FusionCache` | 2.10.0 |
| `ZiggyCreatures.FusionCache.Serialization.SystemTextJson` | 2.10.0 |
| `Google.Protobuf` | 3.37.0 |
| `Grpc.AspNetCore`, `Grpc.Core.Api` | 2.85.0 |
| `Grpc.Tools` | 2.86.0 |
| `Polly` | 8.9.1 |
| `System.Threading.RateLimiting` | 11.0.1 |
| `MiniExcel` | 2.0.1 |
| `Serilog.Extensions.Logging` | 11.0.1 |
| `Serilog.Sinks.File` | 8.0.0 |
| `System.IO.Hashing` | 11.0.1 |
| `System.Drawing.Common` | 9.0.0 |
| `Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI` | 4.0.1 |
| `Starward.HPatch` | 0.1.1 |
| `Starward.SharpSevenZip` | 2.0.130 |
| `Starward.GameInput` | 0.3.1 |
| `Starward.Assets` | 0.7.2 |
| `Vanara.PInvoke.Kernel32`, `.User32`, `.DwmApi`, `.DXGI`, `.Ole`, `.SetupAPI`, `.Shell32` | 5.0.8 |
| `H.InputSimulator` | 1.5.0 |

`Starward.Codec` is not restored as a NuGet package because it only ships a Windows TFM. The original `0.5.2` assembly is kept at `third_party/Starward.Codec/0.5.2/Starward.Codec.dll` and referenced directly; its native codec calls are mapped to system libraries by `src/Starward.Linux` (`CodecNativeLibraries`).

### Test packages

| Package | Version |
|---|---|
| `Microsoft.NET.Test.Sdk` | 18.0.1 |
| `xunit` | 2.9.3 |
| `xunit.runner.visualstudio` | 3.1.5 |

### System libraries and tooling (Arch Linux)

The three `packaging/aur/` PKGBUILDs (all variants) declare the same Arch runtime dependencies; the Linux port also binds these native libraries at runtime:

| Component | Source / purpose |
|---|---|
| .NET runtime, ASP.NET Core runtime | `dotnet-runtime`, `aspnet-runtime` (application target `net11.0-desktop`) |
| GTK 3, libjpeg-turbo, fontconfig, freetype2 | Uno Platform Skia/HarfBuzz/GTK stack |
| libjxl (`libjxl`, `libjxl_threads`, `libjxl_cms`) | JPEG XL decoding through `Starward.Codec` |
| libavif | AVIF decoding through `Starward.Codec` |
| lcms2 (`liblcms2`) | Color management through `Starward.Codec` |
| libultrahdr (`libuhdr`) | UltraHDR images; optional, degrades automatically when missing (`optdepends`) |
| VLC (`libvlc`) | Video wallpaper playback via `LibVLCSharp` (`VideoWallpaperPlayer`) |
| libmpv (`libmpv.so.2`, provided by Arch `mpv`) | mpv render API used by `MpvNative` / `MpvRenderPlayer` (loaded dynamically at runtime; listed in the PKGBUILD `depends`) |
| xdg-desktop-portal | Screenshots and file pickers (optional) |
| git | Required by `tools/forks.sh` during sync/build setup |
