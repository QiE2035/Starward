# 依赖补丁台账

规则见 `AGENTS.md` 的「fork 即用，PR 顺带」：依赖有缺口就补依赖本身，不在应用层绕路；每处补丁必须记账（改了什么、为什么、怎么跟随上游）；临时垫片必须挂上游 issue 编号。

依赖指 Uno、Tmds.DBus、Silk.NET 这类第三方；Starward 自身的服务层不记在这里，它的复用问题记 `state.md` 的缺口台账。

## 状态说明

| 标记 | 含义 |
|---|---|
| 待补 | 缺口已核实，补丁未写 |
| 补丁中 | 补丁已写、未编译/未接入 |
| 已接入 | 项目引用本地构建的包，行为已用应用验证 |
| 已上游 | 上游已合并，本地补丁可以删 |

## 台账

| 编号 | 依赖与版本 | 缺口（证据） | 补丁位置 | 状态 |
|---|---|---|---|---|
| P1 | Uno.UI 7.0.65 | `CoreWebView2Environment.CreateWebResourceResponse(...)` 无条件 `throw ApiInformation.CreateNotImplementedException`。反编译 `uno.winui/7.0.65/lib/net11.0/Uno.UI.dll`：`Microsoft/Web/WebView2/Core/CoreWebView2Environment.cs:173-176` | Uno 源 `src/Uno.UI/UI/Xaml/Controls/WebView/Core/CoreWebView2Environment.cs` | 待补 |
| P2 | Uno.UI 7.0.65 | `ISupportsWebResourceRequested` 是 internal，外部 provider 无法实现。证据：`Uno/UI/Xaml/Controls/ISupportsWebResourceRequested.cs:6`；`CoreWebView2.cs:1203` 用 `_nativeWebView is ISupportsWebResourceRequested` 查找 | Uno 源 `src/Uno.UI/UI/Xaml/Controls/WebView/Native/ISupportsWebResourceRequested.cs` | 待补 |
| P3 | Uno.UI.WebView.X11 7.0.65 | provider 没实现 `WebResourceRequested` / `AddWebResourceRequestedFilter`：反编译三个类型只有 `WebMessageReceived`（`X11NativeWebView.cs:518-529`）与 `ExecuteScriptAsync`（`:375`）；最新稳定版就是 7.0.65，`7.2.0-dev.5` 的 provider 同样没有 | Uno 源 `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.cs` | 待补 |
| P4 | Uno 的 Skia/X11 宿主 | NVIDIA 下 WebKitGTK DMABUF 渲染白屏；应用侧现在靠 `WEBKIT_DISABLE_DMABUF_RENDERER=1` 自重启规避（`src/Starward.Linux/Interop/WebViewEnvironment.cs`） | 待定位：Uno 里创建 WebKitGTK `WebKitWebView` 的宿主代码 | 待补 |
| P5 | Uno（AppLifecycle） | `RedirectActivationToAsync` 是空实现 `Task.CompletedTask.AsAsyncAction()`，注释自述 "Uno only ever resolves the current instance today"：Uno 源 `src/Uno.WinRT/Microsoft/Windows/AppLifecycle/AppInstance.cs:116-117`；应用侧因此自建 `src/Starward.Linux/Interop/SingleInstanceService.cs`（183 行 socket） | Uno 源同一文件 + X11 宿主的单实例转发 | 待补 |
| P6 | Uno（Windows.Graphics.Capture） | 只有生成桩，编译期就报 `Uno0001 ... is not implemented in Uno`（`GraphicsCapturePicker`）；仓库里 `src/Uno.WinRT/Generated/3.0.0.0/Windows.Graphics.Capture/` 之外无实现。应用侧用 `src/Starward.Linux/Capture/ScreenshotPortal.cs` 走 portal | 需在 Uno 里新增 Skia 实现（portal ScreenCast） | 待裁决（工作量等于新写一个 WinRT 面） |
| P8 | Uno（Launcher） | `LaunchFolderAsync`（两个重载）在生成代码里无条件 throw（`src/Uno.WinRT/Generated/3.0.0.0/Windows.System/Launcher.cs:104-113`），只有 `LaunchUriAsync` 有 Skia 实现 | 不阻塞：`LaunchUriAsync(new Uri(path))` 走 `file://`，xdg-open 交默认文件管理器，行为等价 | 待裁决 |
| P7 | Tmds.DBus 0.21.2（高层） | 高层 `Properties.GetAll` 报 `UnknownMethod`（记载于 `state.md` 的 D8/缺口台账），本地 0.21.2 与 0.95.2 两个包都在 | 待定位 `Tmds.DBus` 的 `Properties` handler | 待补（垫片 `src/Starward.Linux/Tray/StatusNotifierItemHost.cs` 尚未挂 issue 编号） |

## 勘误（曾被我当缺口、核实后不是）

| 依赖 | 曾记的结论 | 核实结果 |
|---|---|---|
| Silk.NET.SDL | "nuget 不可达，只能手写 uinput" | `api.nuget.org` 返回 302；`dotnet add package Silk.NET.SDL --version 2.21.0` 3.47 s 还原成功。**已改回**：`src/Starward.Linux/Gamepad/SdlGamepads.cs` 用 SDL 做设备发现与按钮编号，`InputDevices`/`InputEventReader`（evdev 位图解析）删除 |
| Uno `Windows.System.Launcher` | "可能未实现，所以自建 portal" | 已实现：Uno 源 `src/Uno.WinRT/System/Launcher.skia.cs:23-31` + `LinuxLauncherExtension.skia.cs`；真机验证 `STARWARD_PROBE=cloud` → 日志 `opened the cloud game page` 且 msedge 起了 22 个进程。应用侧 `OpenUriPortal`（106 行）已删除，三处调用改回 `Launcher.LaunchUriAsync` |
| CommunityToolkit.WinUI.* | 以为没有 Linux 目标 | 每个包都带 `net9.0` TFM，可直接引用 |
| Tmds.DBus.Protocol 的 `MessageWriter` | 曾以为可以传参 | 是携带写偏移的 ref struct，传参等于传副本（本项目的使用错误，不是依赖缺口） |

## 跟随上游的方式

1. 本地构建：`git clone --depth 1 --branch <tag> https://github.com/unoplatform/uno`，改完 `dotnet pack` 到本地 feed（`nuget.config` 里加 `<add key="local-uno" value="/path/to/feed" />`）。
2. 版本钉住：`Directory.Packages.props` / `Uno.Sdk` 的版本与 fork 的 tag 必须一致，升级时先 rebase 补丁。
3. 上游 PR：补丁稳定后按 Uno 的 `CONTRIBUTING.md` 提 PR；合并后删除本地 feed 引用，本表状态改「已上游」。

## 变更日志

- 2026-12-07 建立台账：核实 P1–P7 的证据行号，登记四条勘误。
- 2026-12-07 手柄改回依赖：新增 `SdlGamepads`（`Silk.NET.SDL 2.21.0`），删除 `InputDevices.cs`、`InputEventReader.cs`，`GamepadGuideService` 只把 `ControllerButtonGuide`/`Back`/`Misc1` 翻成和弦。真机日志 `gamepad reader started on SDL device 0 (Starward Virtual Pad)`。
- 2026-12-07 P8 登记；`OpenUriPortal` 删除，`SettingsPage`（2 处）与 `LauncherPage`（1 处）改回 `Windows.System.Launcher.LaunchUriAsync`，真机确认浏览器被拉起。
