# 依赖补丁台账

> **唯一职责**：每一处 fork 依赖补丁与平台替代（非依赖补丁）的动机、位置、影响面与跟随上游的方式。
> **不负责**：功能设计与验收（见 `requirements.md` / `acceptance-table.md`）。
> 更新时机：新增、撤销或升级任意一处补丁/平台替代时。

规则见 `AGENTS.md` 的「fork 即用，PR 顺带（2026-12-20 用户裁定）」：依赖缺能力就 fork 依赖源码改依赖（通用修复，不含 Starward 专属内容），不在应用层绕路；不做假程序集/门面、构建期 IL 改包，不覆盖 `~/.nuget/packages`。Starward 特有的替代写在下面「平台替代（非依赖补丁）」表。

依赖指 Uno、CommunityToolkit、Tmds.DBus、Silk.NET 这类第三方；Starward 自身服务层的问题记 `status.md` 的阻塞表。

## 状态说明

| 标记 | 含义 |
|---|---|
| 待补 | 缺口已核实，补丁未写 |
| 补丁中 | 补丁已写、未编译/未接入 |
| 已接入 | 项目引用本地构建的包，行为已用应用验证 |
| 已上游 | 上游已合并，本地补丁可以删 |

表中还使用「已闭环」「已结案」「已撤销」：分别表示无需 fork 的已验证旁路、按平台差异关闭、补丁取消，均不是待办。

## 依赖补丁的形态（2026-12-20 用户裁定）

依赖补丁只保留一种形态：**fork 仓库分支上的 commit**。

- 本仓库根 `forks.lock.json` 固定 fork 的 repo / branch / commit，以及 GitHub Release 上 `.nupkg` 的 URL 与 sha256；
- `tools/forks.sh sync` 把包同步到 `artifacts/forks-feed`（校验 sha256）；`build-local` 可从本地 fork 重建同一 feed；
- 根 `nuget.config` 用 `globalPackagesFolder=.nuget/packages` 隔离包缓存，并用 `packageSourceMapping` 把 fork 包固定到 `starward-forks` 源；
- fork 仓库用 `build/linux-packages.sh` 构建并打包，产物发 GitHub Release（不发 nuget.org），二进制不入本仓库。

| fork | 仓库 / 分支 | 当前 commit | Release (tag) | 负责内容 |
|---|---|---|---|---|
| Uno | `QiE2035/uno` `linux-fixes` | `eb9b7a7b` | `linux-fixes-7.0.65` | 下表中所有 P 补丁（Uno 7.0.65 源码修复；旧 P13 的 `Matrix5x4` public 也在 fork `52ae6417`；2026-12-20 新增 P3 消息桥、P37、P38、P39；2026-12-22 P3 增加 XHR 桥、P8 实现 LaunchFolderAsync、P40 修复关闭窗口后辅助功能树访问；2026-12-26 P34 改为 `MakeCurrent` 绑窗口 drawable） |
| CommunityToolkit | `QiE2035/Windows` `linux-fixes` | `ca03b890` | `linux-fixes-8.2.251219` | 8.2.251219 六个包按 Uno 7.0.65 / net11.0 重建（取代旧 P14/P22/P28 的做法） |
| Tooling（Windows fork 的子模块） | `QiE2035/Tooling-Windows-Submodule` `linux-fixes` | `03dd4494` | — | Uno 版本 5.5.87→7.0.65、TFM net9.0→net11.0 |

旧 P13/P14/P15/P22/P28 已于 2026-12-20 删除：P13 由 Uno fork 源码提交承担；P15 由 Interactivity.WinUI 4.0.1 修复；P14/P22/P28 由 CommunityToolkit fork 重建与 Uno fork 兼容修复取代。

## 台账

| 编号 | 依赖与版本 | 缺口（证据） | 补丁位置 | 状态 |
|---|---|---|---|---|
| P1 | Uno.UI 7.0.65 | `CoreWebView2Environment.CreateWebResourceResponse(...)` 无条件 `throw`（反编译 `uno.winui/7.0.65/lib/net11.0/Uno.UI.dll`：`Microsoft/Web/WebView2/Core/CoreWebView2Environment.cs:173-176`） | Uno 源 `src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2Environment.cs`（改真实实现）+ 新增 `src/Uno.UI/UI/Xaml/Controls/WebView/Core/NativeWebResourceResponse.cs` | 已接入（登录页每个 `.js`/`.css` 都由它合成响应，真机渲染完整） |
| P2 | — | 原判「`ISupportsWebResourceRequested` internal 导致 provider 无法实现」**不成立**：`src/Uno.UI/AssemblyInfo.cs:19` 已有 `[assembly: InternalsVisibleTo("Uno.UI.WebView.X11")]`，provider 直接实现即可 | 无需改动 | 已取消（勘误） |
| P3 | Uno.UI.WebView.X11 7.0.65 | provider 没有 `WebResourceRequested` / `AddWebResourceRequestedFilter`（反编译只有 `WebMessageReceived`、`ExecuteScriptAsync`；7.2.0-dev.5 同样没有）；且页面 `fetch` 在 WebKitGTK 下无法用 https→http 回环（混合内容被拦） | 新增 `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebResourceRequested.cs`：① 顶层导航走回环端点（**主机名**承载原始站点：`<host>.localhost:port`，`*.localhost` 解析到 `::1`，`http://*:port/` 监听），过滤器 → 事件 → 响应/透传；② 页面 `fetch` 走 document-start 脚本消息桥（`__uno_resource_request`/`__uno_resource_response`，见 `6ac7a695`），宿主用同一个 `WebResourceRequested` 处理器作答并回写 `Response`（并发经 `_webResourceRequestGate` 串行） | 已接入（真机：文档与绝对路径子资源的回环还原正常；脚本消息桥合成响应已闭环；2026-12-20 过场动画页 `fetch` 真机加载 310/310 条资源（`status.md` F103）；2026-12-22 补 XHR 桥（`9042168a`，F107），真机 HYP 登录页测试 XHR 返回 200/1574） |
| P4 | Uno 的 Skia/X11 宿主 | NVIDIA 下 WebKitGTK DMABUF 渲染白屏（`Failed to create GBM buffer of size …`） | **不需要改 Uno**：开关必须在 WebKit 的 GL 初始化之前进入进程环境，而那一刻仍在应用进程内 —— 用 `libc setenv` 直接写 C 环境（`src/Starward.Linux/Interop/WebViewEnvironment.cs` 的 `NativeWriter`），不再自重启 | 已闭环，见下条 |
| P5 | Uno（AppLifecycle） | `RedirectActivationToAsync` 原本是空实现，`FindOrRegisterForKey` 永远返回当前实例（等价于没有单实例） | 在 Uno 里实现跨进程转发：`src/Uno.WinRT/Microsoft/Windows/AppLifecycle/AppInstance.Redirection.cs` —— 每个 key 一个 Unix 域套接字（`$XDG_RUNTIME_DIR/uno-appinstance/<key>.sock`），先 `Connect` 成功即「已有实例」、失败则 `Bind`+`Listen` 成为属主；属主用后台 accept 循环收 JSON 行（`kind`/`commandLine`/`uri`）并触发 `Activated`；`UnregisterKey()` 关监听并删套接字 | 已闭环，见下条 |
| P6 | Uno（Windows.Graphics.Capture） | **平台级 API 形状绑定 D3D，不是可填的实现缺口**。证据：`src/Uno.WinRT/Generated/3.0.0.0/Windows.Graphics.Capture/Direct3D11CaptureFrame.cs:27` 的 `Surface` 返回 `Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface`（D3D11 纹理面，Uno 无 D3D 层），`:31` 抛 `ApiInformation.CreateNotImplementedException`；`GraphicsCapturePicker.cs` 25 行全桩；`GraphicsCaptureItem` 的 `TryCreateFromWindowId(WindowId)` 语义即 HWND | 不收编：填它等于发明一个假的 `IDirect3DSurface` | **结案（平台差异）**。应用侧 `src/Starward.Linux/Capture/ScreenshotPortal.cs` 走 `org.freedesktop.portal.Screenshot` 是契约层的正确等价物，功能 17 验收 ✅ |
| P7 | Tmds.DBus | **不是垫片，账记错了**。`src/Starward.Linux/Starward.Linux.csproj:20` 引用的是 `Tmds.DBus.Protocol 0.95.2` —— 同项目当前 API（nuspec："Modern, low-level, high-performance D-Bus library for .NET that is NativeAOT compatible"），它本来就要求实现 `IPathMethodHandler` 自己写编解码；`Tmds.DBus 0.21.2` 是旧的 codegen 包（`RegisterObjectAsync` + 生成的导出对象），也是当初 `Properties.GetAll` 报 `UnknownMethod` 的那条路 | 无需 fork；`status-notifier` 那份手写实现就是该库的正常用法 | **结案（非垫片）**，`m0-desktop.md` 的旧表述一并更正 |
| P8 | Uno（Launcher） | `LaunchFolderAsync`（两个重载）在生成代码里无条件 throw（`src/Uno.WinRT/Generated/3.0.0.0/Windows.System/Launcher.cs:104-113`），只有 `LaunchUriAsync` 有 Skia 实现；上游 14 处「打开文件夹」入口调用它 | fork `b8883d31`：生成代码在 `__SKIA__` 下转调 `Launcher.skia.cs` 的 `LaunchFolderPlatformAsync`，用 `xdg-open <StorageFolder.Path>` 打开文件夹（校验存在性，失败返回 false）；`FolderLauncherOptions.ItemsToSelect` 无等价能力，只打开所在文件夹 | 已接入（2026-12-22 两重载探针均返回 true，`status.md` F108；Uno 包已发布并更新 lock） |
| P9 | Uno.UI + Uno.UI.WebView.X11 7.0.65 | WebView2 的消息面在 Uno 上全是桩：`AddScriptToExecuteOnDocumentCreatedAsync`、`RemoveScriptToExecuteOnDocumentCreated`、`PostWebMessageAsJson`、`PostWebMessageAsString` 都 `throw`（`src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2.cs`），provider 只注册了 WebKit 的脚本消息处理器 `unoWebView`，**没有 `window.chrome.webview`**，于是照 Edge 写的页面（米哈游登录 bundle）一个消息也发不出来 | Uno 源：新增 `src/Uno.UI/UI/Xaml/Controls/WebView/Native/ISupportsWebMessageApi.cs`（能力接口，避免改 `INativeWebView` 打破 Android/Wasm 实现）+ `CoreWebView2` 手写四个成员并删生成桩；provider 新增 `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebMessageApi.cs` —— 文档起始注入 `chrome.webview` shim（`postMessage` → `webkit.messageHandlers.unoWebView`，`addEventListener('message')` ← `__dispatch`），`PostWebMessage` 反过来调用 `__dispatch` | 已接入（真机回环：页面 `postMessage` 到宿主、宿主 `PostWebMessageAsJson` 回页面，截图 `screenshots/webview-message.png`；登录 bundle 自己用上 `HYPClient`/`CefViewQuery` 并渲出深色登录框，`screenshots/hyp-login-host.png`） |
| P10 | Uno.UI + Uno.UI.WebView.X11 7.0.65 | `CoreWebView2.WebResourceResponseReceived` 在 Uno 上整个缺失（生成代码只有空壳，provider 无从上报），而米哈游登录要读页面 `POST /account/login` 的响应体才能拿 stoken | Uno 源：新增 `ISupportsWebResourceResponseReceived.cs`（`WebResourceResponseInfo` record + 能力接口）与 `CoreWebView2WebResourceResponseReceived.cs`（视图带 `StatusCode`/`ReasonPhrase`/`Headers`/`GetContentAsync`，args 的 `Request` 用观察到的 URI/Method）；`CoreWebView2` 手写事件，首个订阅者打开捕获。provider 新增 `X11NativeWebView.WebResourceResponseCapture.cs`：WebKitGTK 拿不到响应体（`WebKitWebResource` 只给 URI/头，data 信号无托管封装），改为在文档起始注入脚本包装页面自己的 `fetch` 与 `XMLHttpRequest`，把 status/headers/body（base64，上限 512KB）经 `unoWebView` 消息通道回传，命中 `__uno_response` 的消息不再转发给应用的 `WebMessageReceived` | 已接入（真机回环页 fetch + XHR 两条都上报 200 与 25 字节体；HYP 登录页运行时也能上报，被页面取消的请求 status=0 一律丢弃） |
| P11 | Uno.UI.SourceGenerators 7.0.65 | Uno XAML 生成器不认 `{x:Null}`：`Prop="{x:Null}"` 报「NullExtension could not be found」，`x:Bind` 参数里的 `x:Null` 让整页失败 | `src/SourceGenerators/.../XamlFileGenerator.cs`（`BuildExtendedProperties` 跳过、`BuildLiteralPropertiesWithFilter` 直接写 `null`）、`XBindExpressionParser.PathRewrite.cs`（空参数剔除、`x:Null`→`null`） | 已接入（fork `0c8e9047`，补丁保留在 fork 分支的对应 commit） |
| P12 | Uno.UI.SourceGenerators 7.0.65 | x:Bind 实参里的字面量原样写进生成代码，字符串里的 `\` 变成非法转义（`DailyNoteButton.xaml:483` 的 `HH\:mm`） | Uno 源 `src/SourceGenerators/Uno.UI.SourceGenerators/XamlGenerator/Utils/XBindExpressionParser.cs`（`EscapeLiteral`） | 已接入（fork `c96d6d64`；补丁保留在 fork 分支的对应 commit） |
| P16 | Uno.UI XAML 生成器 | 在 `Features/Widget/PointsPanel.xaml` 上抛 `Sequence contains more than one matching element` | 待定位（生成器源码 `XamlFileGenerator.cs:1041`） | 待补 |
| P17 | CommunityToolkit.WinUI.Extensions | 原目的：让 `AttachedDropShadow` 能进 `DependencyObject` 位置。**已撤销**——`AttachedShadowBase` 引用的 `IDependencyObjectStoreProvider`/`DependencyObjectStore` 在 Uno 7 已被删除，重挂基类后运行时仍 `TypeLoadException`；改为按例外 E1 去掉上游两处 XAML 的文字阴影，补丁脚本已删除 | — | 已撤销（2026-12-08） |
| P18 | Uno.UI.SourceGenerators 7.0.65 | x:Bind 实参里的负数被当成标识符解析：`{x:Bind local:ShiyuDefensePage.ElementWeaknessVisibility(IceWeakness, -1)}` 报 `UXAML0001: Invalid identifier character -`（`XBindExpressionParser.CoreParser.cs` 的 `ParseXBindArgument` 只认 `char.IsDigit(Current)`） | `src/SourceGenerators/Uno.UI.SourceGenerators/XamlGenerator/Utils/XBindExpressionParser.CoreParser.cs`（允许前导 `-`） | 已接入（fork `58fd07e3`，补丁保留在 fork 分支的对应 commit；生成器随 `uno.winui` 包投放，见「程序集与包对应」） |
| P19 | Uno.WinRT 7.0.65 | `Microsoft.UI.Windowing.DisplayArea` 在 Skia 侧整块 `[Uno.NotImplemented]`：上游 6 处调用（`GameSettingPage.InitializeResolutionItem`、`BackgroundViewWindow:54`、`CutsceneResourceWindow:50`、`BBSWebBridgeWindow:88`、`SimulateInputTipsWindow:121`）一调即抛 `NotImplementedException` | `src/Uno.WinRT/Generated/3.0.0.0/Microsoft.UI.Windowing/DisplayArea.cs`（守卫去掉 `__SKIA__`）+ 新增 `src/Uno.WinRT/Microsoft/UI/Windowing/DisplayArea.cs`：单显示器模型，`Primary` 由 `DisplayInformation.GetOrCreateForWindowId(AppWindow.MainWindowId)` 的像素尺寸推导，`GetFromWindowId` 按窗口中心归属，`CreateWatcher()` 抛 `NotImplementedException` | 已接入（由 Uno fork 打包进 nupkg） |
| P20 | Uno.WinRT 7.0.65 | `Microsoft.Graphics.Display.DisplayInformation` / `DisplayAdvancedColorInfo` 同为 `[Uno.NotImplemented]` 生成桩：上游 `GameSettingPage:236` 的 `CreateForWindowId` 抛 `NotImplementedException`，被上游 `catch` 吞掉 → `InitializeGameSettingAsync` 断在分辨率与 HDR 之前，页面恒显示 0×0、全屏不勾选 | `src/Uno.WinRT/Generated/3.0.0.0/Microsoft.Graphics.Display/{DisplayInformation,DisplayAdvancedColorInfo}.cs`（守卫去掉 `__SKIA__`）+ 新增 `src/Uno.WinRT/Microsoft/Graphics/Display/{DisplayInformation,DisplayAdvancedColorInfo}.cs`：报 SDR（sRGB 原色、白点 80 nit、无 HDR 元数据），`AdvancedColorInfoChanged` 无事件源 | 已接入；语义是「本后端没有 HDR」而非占位 —— Linux HDR 直通归合成器，报不支持比假报支持正确 |
| P21 | Uno.UI.WebView.X11 7.0.65 | 回环供给页面后，页面里的绝对地址 API 变跨源，axios 报 `Network Error` | `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebResourceRequested.cs`（`ApplyCors`、`OPTIONS` 直接 204、转发时改写 `Origin`/`Referer`） | 已接入（fork `9c15041b`，补丁保留在 fork 分支的对应 commit）；SMS 登录仍报网络异常，见 `status.md` 阻塞 |
| P23 | Uno.UI 7.0.65（fork） | `Pivot.SynchronizeSelectedItem()` 直接解引用 `_staticHeader`，而它只在 `OnApplyTemplate` 赋值；XAML 里声明 `PivotItem` 并设 `SelectedIndex` 时 `ItemCollectionChanged` 先到 → `NullReferenceException`（`GenshinBeyondGachaPage` 首个撞上） | fork `src/Uno.UI/UI/Xaml/Controls/Pivot/Pivot.cs`（方法开头 `if (_staticHeader is null) return;`，索引访问加 `Children.Count` 越界保护），补丁保留在 fork 分支的对应 commit | 已接入（fork `c404c6ac`；`GenshinBeyondGachaPage` 渲染 819×512） |
| P24 | Uno.UI 7.0.65（fork） | `FrameworkTemplate`/`ControlTemplate`/`DataTemplate`/`ItemsPanelTemplate` 的 `(object? owner, FrameworkTemplateBuilder? factory)` 构造函数是 `internal`，第三方预编译 XAML 调用它即 `MethodAccessException`（WinUI 对应构造函数是公开的） | fork 同四个文件改 `public`，补丁保留在 fork 分支的对应 commit | 已接入（fork `c404c6ac`；让第三方预编译 XAML 的模板能建起来） |
| P27 | Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI `3.0.3` | 3.0.3 的 `Microsoft.Xaml.Interactivity.dll` 引用 Uno 6 的 `Uno.UI.Toolkit`（Uno 7 已删）→ 默认构建启动即 `TypeInitializationException` | 钉到 `4.0.1`（首个不引用它的版本），app csproj | 已接入（默认构建正常启动） |
| P29 | `uno.winui.webview.x11` `7.0.65` | provider 的 `X11NativeWebView` 没实现 `ISupportsWebViewProfile`，而 `CoreWebView2.Profile` 是能力接口转发 → 上游 `CutsceneResourceWindow` / `UpdateWindow` / `ZZZGachaInfoWindow` 一设 `Profile.PreferredColorScheme` 就抛 `NotImplementedException`，被 `catch` 后 `Close()`，窗口一闪就关 | fork `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.Profile.cs`（新文件，`ISupportsWebViewProfile`：空 profile 名、`ProfilePath` 取已有的 WebKit 数据目录、非 InPrivate、下载目录与 `PreferredColorScheme` 仅存值）；补丁原文保留在 fork 分支的对应 commit；该程序集在 fork 里以 **Release** 构建（已验证；Debug 自建件同样能渲染），由 Uno fork 的 `build/linux-packages.sh` 打包进 nupkg | 已接入（`CutsceneResourceWindow` 常驻、页面渲染；`PreferredColorScheme` 不驱动 WebKitGTK 的实际配色，属后端限制） |
| P30 | `uno.winrt` `7.0.65`（`Microsoft.UI.Windowing.AppWindow`） | `AppWindow.MoveAndResize(RectInt32[, DisplayArea])` 在 Skia 下是 `[Uno.NotImplemented]` 生成桩（`ApiInformation.TryRaiseNotImplemented`，空操作），而上游 `src/Starward/Features/WindowBase.cs:126-137 CenterInScreen` 只用这一个调用摆窗口 → 每个窗口都停在 X11 宿主默认尺寸（真机 kwin-mcp 读到 819×512 逻辑，上游要 1200×676 DIP） | fork `ff344d8a`：生成件去掉 `__SKIA__` 守卫，`src/Uno.WinRT/Microsoft/UI/Windowing/AppWindow.cs` 里 `#if __SKIA__` 实现为 `Move` + `Resize`（X11 没有合并请求；单位是物理像素，与 `Resize` 一致）；补丁原文保留在 fork 分支的对应 commit | 已接入（配合 `WindowBase.CenterInScreen` 的延迟定位缝，窗口实测 1200×676 DIP / 1500×845 物理） |
| P31 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.FrameworkElement`） | CommunityToolkit 的 Segmented 样式在解析资源时取 `FrameworkElement.BackgroundProperty`，而 WinUI 把该成员声明在 `Control` 上 → Skia 下抛 `MissingMethodException: Method not found: "Microsoft.UI.Xaml.DependencyProperty Microsoft.UI.Xaml.FrameworkElement.get_BackgroundProperty()"`，凡是包含 Segmented 的页面（`GenshinBeyondGachaPage`、`StygianOnslaughtPage`）根本加载不出来 | fork `54a9628d`：`src/Uno.UI/UI/Xaml/FrameworkElement.cs` 加 `public static DependencyProperty BackgroundProperty => Microsoft.UI.Xaml.Controls.Control.BackgroundProperty;`；`Control`/`Panel`/`Border`/`ContentPresenter`/`ItemsRepeater`/`ScrollPresenter` 六处声明补 `new` 消除 `CS0108` | 已接入（`tests/Starward.Tests/LinuxSmoke/FrameworkElementShimTests` 锁成员存在；两个页面要 HoYoLAB 登录才能真机打开，按 `R8.1` 未做端到端） |
| P32 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.Controls.SplitView`） | 模板的*打开*状态用 Storyboard 把 `LightDismissLayer` 的 `Visibility` 设为 `Visible`，而*关闭*状态（`ClosedCompactLeft` 等）只重设面板几何、不回收它；Storyboard 的值会留下来 → 面板关掉后那颗 `Fill="Transparent"` 的矩形仍然覆盖整个内容区并且可命中，把 Frame 里所有页面的 hover/click 全吃掉（左侧导航条在它之上，所以还能点）。真机症状：`NavigationView`（`PaneDisplayMode=LeftCompact`，`CompactOverlay`）只要面板展开过一次，之后 select 游戏进游戏页，内容区完全无 hover、无点击、Tab 也不进 | fork `b4d013e5`：`src/Uno.UI/UI/Xaml/Controls/SplitView/SplitView.cs` 新增 `UpdateLightDismissLayer()`（`Visible` + 可命中 = `IsPaneOpen && DisplayMode is Overlay or CompactOverlay`），在 `OnDisplayModeStateChanged` 末尾与重写的 `UpdateVisualState` 里各调一次 | 已接入（由 Uno fork 打包进 nupkg；真机 `安装游戏` 按钮 hover 像素由 `srgb(138,167,175)` 变 `srgb(148,174,182)`、点击弹出「选择安装路径」对话框） |
| P33 | `uno.winui` `7.0.65`（`Uno.WinUI.Graphics2DSK` / `Uno.UI.Composition.Skia`） | `SKCanvasElement.RenderOverride` 只给 `SKCanvas`，拿不到画布所属的 `GRContext` → 从外部渲染器（mpv）借来的 GL 纹理无法用 `SKImage.FromAdoptedTexture` 包成图像（没有上下文参数），把纹理画进 Skia 只能先拷回 CPU，零拷贝不成立 | fork `a80aa68a`：① 新增 `src/Uno.UI.Composition.Drawing/IGraphicsContextProvider.cs`（`object? GraphicsContext { get; }`）；② `SkiaDrawingFactory` 实现它，`GraphicsContext => _glContext`；③ `SKCanvasElement` 增加 `protected GRContext? RenderContext`（`SKCanvasVisual.Paint` 里由 `session.Session.Factory as IGraphicsContextProvider` 传入，try/finally 置空）；④ 新增 `IGraphicsContextCurrent`，`X11OpenGLGraphicsContext` 实现 `MakeCurrent()` 并在 paint 期间包一层作用域 | 已接入（由 Uno fork 打包进 nupkg；真机视频壁纸在 `SKCanvasElement` 上逐帧可见） |
| P34 | `uno.ui.runtime.x11` `7.0.65`（`X11OpenGLGraphicsContext`） | 外部渲染器在 paint 阶段取「当前上下文」时，`present()` 之外没有当前 drawable：有时完全没有上下文，mpv 判定 `OpenGL not initialized` / `not supported`，建不出渲染上下文。fork `931ad856` 曾改为在 `MakeCurrentExternal()` 建 pbuffer 并 `glXMakeCurrent` 到 pbuffer；2026-12-26 实测在 NVIDIA GLX + XWayland 下，UI 线程把共享 context 临时绑到 pbuffer 后，随后的 `glXSwapBuffers` 会偶发呈现空 back buffer（视频壁纸播放时整窗透明 10–20 ms；`status.md` F119） | fork `931ad856` 新增公开的 `MakeCurrent()`（绑定 + 返回还原作用域）；fork `eb9b7a7b` 去掉 pbuffer 路径，`MakeCurrent()` 直接 `MakeCurrentRaw()` 绑窗口 drawable（与 compositor 同一 drawable；独立 GLX 测试确认窗口默认 FBO 对该 context 完整 `0x8CD5`，mpv 渲染上下文正常创建） | 已接入（由 Uno fork 打包进 nupkg；2026-12-26 独立真机采样 300 s 0 次全零帧、视频正常播放） |
| P35 | `uno.ui.runtime.x11` `7.0.65`（`X11OpenGLGraphicsContext`） | UI 线程 paint 阶段 `MakeCurrent()`（mpv 外部渲染器要绑定 GL 上下文）与 X11RenderThread 的 `AcquireRenderTarget`..`Present` 并发操作同一个 GLX 上下文：GLX 上下文同一时刻只能在一个线程上为当前，`glXMakeCurrent` 会静默失败，外部渲染器就在「无上下文」状态下跑 GL 调用（曾表现为首帧槽创建全失败、画面抖动） | fork `a5c490cc`：`X11OpenGLGraphicsContext` 增加 `_glOwnerLock`，`AcquireRenderTarget()` 持有到 `Present()` 结束，`MakeCurrent()` 的绑定与返回的还原作用域全程持锁（`Monitor.Enter/Exit` + `X11Helper.XLock` 管 X 调用） | 已接入（由 Uno fork 打包进 nupkg；真机视频壁纸 40 s+ 稳定、无崩溃） |
| P36 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.Controls.Primitives.ListViewItemPresenter`） | WinUI 的 `ListViewItemPresenter` 通过 `ContentMargin` 给列表项内容留出间距，Uno 的 `ListViewItem` 模板用 `ContentMargin="{TemplateBinding Padding}"` 传入该值，但 Uno 的 `ListViewItemPresenter` 继承 `ContentPresenter` 且完全忽略 `ContentMargin` → 游戏选择页顶部图标/列表项紧贴、没有间距 | fork `c073cf03`：`src/Uno.UI/UI/Xaml/Controls/Primitives/ListViewItemPresenter.cs` 在构造函数里 `RegisterPropertyChangedCallback(ContentMarginProperty, ...)`，把 `ContentMargin` 转发到 `ContentPresenter.Padding`（`ContentPresenter` 的 measure/arrange 已经正确处理 `Padding`） | 已接入（由 Uno fork 打包进 nupkg；真机复验待做） |
| P37 | `Uno.UI.Runtime.X11` `7.0.65`（X11 窗口） | 窗口标题走 `XStoreName`/`XFetchName`（`WM_NAME` STRING），UTF-8 文本在 KWin 里显示为乱码（实测「è¿åºå¨ç»èµæºç®¡ç」），且没有设置 `_NET_WM_NAME` | fork `9454abee`：`src/Uno.UI.Runtime.X11/UI/Xaml/Window/X11WindowWrapper.cs` 标题 setter 用 `XChangeProperty` 写 `_NET_WM_NAME`（`UTF8_STRING`）并同步写 `WM_NAME`，`XFlush`；getter 优先读 `_NET_WM_NAME`，失败回退 `XFetchName` | 已接入（由 Uno fork 打包进 nupkg；2026-12-20 真机新窗标题「Starward · 过场动画资源管理」正确，`status.md` F103） |
| P38 | `Uno.UI.Runtime.X11` `7.0.65`（原生子窗口叠放） | 上游窗口的 WebKitGTK 视图是独立的 override-redirect X11 子窗口；`AttachNativeElement` 在 `TopX11Window` 被 reparent 之前先 `XRaiseWindow`，reparent/map 顺序把它压回 XAML 内容窗口下面，真机只看到内容窗口的深色背景（KWin 截图空白） | fork `b8103148`：`src/Uno.UI.Runtime.X11/Hosting/X11XamlRootHost.cs` 用 `_attachedSubWindows` 跟踪 `AttachSubWindow`/`DetachSubWindow` 并提供 `RaiseAttachedSubWindows()`；`src/Uno.UI.Runtime.X11/Native/X11NativeElementHostingExtension.cs` 映射原生子窗口后置顶，`X11WindowWrapper.cs` 的 `ShowCore` 在窗口映射后调 `RaiseAttachedSubWindows()` | 已接入（由 Uno fork 打包进 nupkg；2026-12-20 真机过场动画页可见，`status.md` F103） |
| P39 | `Uno.UI.WebView.X11` `7.0.65`（脚本消息处理） | 过场动画「删除」一集时启动器崩溃：`UserContentManagerOnScriptMessageReceived` 在 `result.Dispose()` 之后，桥接/响应捕获分支提前 return，跳过 `GC.SuppressFinalize(value)`；`result.Dispose()` 已经释放 JSValue，`value` 的 finalizer 再对已释放对象调用 `g_object_remove_toggle_ref` → GLib critical / SIGSEGV，随后 .NET 报 `*** stack smashing detected ***` 并 SIGABRT | fork `38200e97`：`src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.cs` 把 `GC.SuppressFinalize(value)` 移到 `result.Dispose()` 之后、所有早退分支之前（与 `ExecuteScriptAsync` 的 JSValue 生命周期约定一致） | 已接入（由 Uno fork 打包进 nupkg；2026-12-20 真机删除一集 51 个 `.usm`/8.45 GB 后进程存活，页面 259/310、38.75/47.20 GB，blocklist 与删除一致；测试文件已从备份恢复。重建后包内 DLL `90bc1a33…` 复验同一删除流程通过，`dotnet test` 361/361） |
| P40 | `Uno.UI.Runtime.X11` `7.0.65`（窗口关闭与辅助功能树） | 设置对话框仍打开时关闭过场动画资源窗口（标题栏 X 或 Alt+F4），`X11XamlRootHost` 先把 `Window.Content=null` 再异步 `DisposeAccessibility`，期间已关闭窗口的辅助功能 `BuildTree` 访问已拆 X 窗口，主进程报 `System.AccessViolationException` 并退出（B12） | fork `63eee8d7`：`src/Uno.UI.Runtime.X11/Hosting/X11XamlRootHost.cs` 在 `Close` 的 `_renderThread.Join()` 后、`_closed.SetResult()` 前同步 `DisposeAccessibility()`；`src/Uno.UI.Runtime.X11/Accessibility/X11Accessibility.cs` 的 `QueueTreeBuild` 回调增加 `_host.Closed.IsCompleted` 守卫 | 已接入（Uno 包重新发布并更新 lock；2026-12-22 真机连续 3 次关闭资源窗口均存活，AT-SPI 连接正确释放，`status.md` F117） |

## 勘误（曾被我当缺口、核实后不是）

| 依赖 | 曾记的结论 | 核实结果 |
|---|---|---|
| Silk.NET.SDL | "nuget 不可达，只能手写 uinput" | `api.nuget.org` 返回 302；`dotnet add package Silk.NET.SDL --version 2.21.0` 3.47 s 还原成功。**已改回**：`src/Starward.Linux/Gamepad/SdlGamepads.cs` 用 SDL 做设备发现与按钮编号，`InputDevices`/`InputEventReader`（evdev 位图解析）删除 |
| Uno `Windows.System.Launcher` | "可能未实现，所以自建 portal" | 已实现：Uno 源 `src/Uno.WinRT/System/Launcher.skia.cs:23-31` + `LinuxLauncherExtension.skia.cs`；真机（2026-12-07）触发云游戏按钮回调 → 日志 `opened the cloud game page` 且 msedge 起了 22 个进程。应用侧 `OpenUriPortal`（106 行）已删除，三处调用改回 `Launcher.LaunchUriAsync` |
| CommunityToolkit.WinUI.* | 以为没有 Linux 目标 | 每个包都带 `net9.0` TFM，可直接引用 |
| Tmds.DBus.Protocol 的 `MessageWriter` | 曾以为可以传参 | 是携带写偏移的 ref struct，传参等于传副本（本项目的使用错误，不是依赖缺口） |

## 跟随上游的方式

1. 本地 fork 放在 `~/projects/github/<repo>`（`uno`、`Windows`；子模块 `Windows/tooling`），分支 `linux-fixes`；一补丁一提交，提交与提交信息只写通用问题，不含 Starward 专属命名。
2. 改完运行 `bash <fork>/build/linux-packages.sh <out>` 产出 `.nupkg` 与 `SHA256SUMS`，在 fork 仓库建 release/tag 并把包与 `SHA256SUMS` 挂上去。
3. 本仓库更新 `forks.lock.json` 里的 commit / release URL / 包 sha256，运行 `tools/forks.sh sync`，再改 `nuget.config` 的映射（仅当包清单变化）。
4. 升级依赖（如 Uno 新版本）时 rebase fork 分支、重新出包、更新 lock；能上游合并就删掉对应补丁与 lock 条目。
5. 本地开发可用 `tools/forks.sh build-local` 从本地 fork 直接出包到同一 feed（要求本地 HEAD 与 lock commit 一致；产物哈希与 release 不同属正常）。

## 程序集与包对应（改 fork 前先对号）

Uno 把不同职责拆在不同程序集、不同包里；`QiE2035/uno` 的 `build/linux-packages.sh` 负责把它们装回对应 nupkg：

| 改的东西 | 程序集 | 包内位置 | 所属 nupkg |
|---|---|---|---|
| XAML 生成器 | `Uno.UI.SourceGenerators.dll` | `analyzers/dotnet/cs/` | `uno.winui` |
| XAML/控件/WebView 宿主 | `Uno.UI.dll` | `lib/net11.0/` | `uno.winui` |
| 合成层 / Matrix5x4 | `Uno.UI.Composition.dll` | `lib/net11.0/` | `uno.winui` |
| 绘制上下文 hand-off | `Uno.UI.Composition.Drawing.dll` | `lib/net11.0/` | `uno.winui` |
| `AppInstance`、WinRT 投影与生成桩 | `Uno.WinRT.dll` + `uno-runtime/net11.0/generic/` | `lib/net11.0/`、`uno-runtime/` | `uno.winrt` |
| X11 后端（指针、窗口、XamlRoot 宿主） | `Uno.UI.Runtime.X11.dll` | `lib/net11.0/` | `uno.winui.runtime.x11` |
| WebView X11 provider | `Uno.UI.WebView.X11.dll` | `lib/net11.0/` | `uno.winui.webview.x11` |
| Skia 组合 | `Uno.UI.Composition.Skia.dll` | `lib/net11.0/` | `uno.winui.composition.skia` |
| `SKCanvasElement` 入口 | `Uno.WinUI.Graphics2DSK.dll` | `lib/net11.0/` | `uno.winui.graphics2dsk` |

CommunityToolkit fork 的 `build/linux-packages.sh` 产出 `CommunityToolkit.WinUI.{Extensions,Helpers,Controls.Primitives,Animations,Behaviors,Controls.Segmented}.8.2.251219.nupkg`（Uno 目标 `lib/net11.0/`）。

## 平台替代（非依赖补丁）

以下是**没有可 fork 的源码或 Linux 平台本身缺失**而在本仓库实现的替代层；不属于依赖补丁，不改变依赖源码，也不使用 shim/IL 改包：

| 位置 | 替代的 Windows 依赖/API | 原因 | 退出条件 |
|---|---|---|---|
| `src/Starward.Compat/ImageEx/ImageEx.cs` | `Scighost.WinUI.ImageEx` | NuGet 包只发 Windows 目标，nuspec `repository` 为空，GitHub Scighost 账号下无对应公开仓库，无法 fork 源码 | Scighost.WinUI 公开源码并支持 Linux/Uno，或上游提供 Uno 构建 |
| `src/Starward.Linux/Widget/WidgetProvidersShim.cs` | `Microsoft.Windows.Widgets.Providers`（WinAppSDK） | Linux 无桌面小组件宿主（WinAppSDK 专属激活模型） | Linux 桌面环境提供小组件宿主/API |
| `src/Starward.Linux/Storage/Pickers.cs` | `Microsoft.Windows.Storage.Pickers`（WinAppSDK 1.7） | Uno 未提供该命名空间；转发到 Uno 的 `Windows.Storage.Pickers`（GTK/portal） | Uno 提供原生实现 |
| `src/Starward.Linux/Drawing/ComputeSharpShim.cs`、`ComputeSharpNamespace.cs` | `ComputeSharp` / `ComputeSharp.D2D1` | D2D1 像素着色器在 Linux 无等价后端；仅镜像上游 shader 编译所需的类型面，数学由 `ShaderKernels` 完成 | 出现可用的跨平台 shader 后端 |
| `src/Starward.Linux/Drawing/Canvas*.cs`、`Effects*.cs` 等 | `Microsoft.Graphics.Win2D` | Win2D 仅 Windows；Uno 7.0.65 的 Win2D 类型是 internal（F60），应用侧不可用 | Uno 公开可用的 Win2D API 面 |
| `third_party/Starward.Codec` + `src/Starward.Linux/Codec/CodecNativeLibraries.cs` + `tools/codec-shims.sh` | `Starward.Codec` 的 Windows 原生依赖 | 纯托管壳可引用原版 dll；系统原生库 + `DllImportResolver`/裸名软链提供解析（R11.2） | Codec 提供 Linux 原生包 |
| `src/Starward/Features/Passport/HypLoginWindow.xaml(.cs)` | Win32 owner 窗口/模态 presenter 在 Linux 无对应能力；Uno 不触发 `DOMContentLoaded`，WebView 初始 `Collapsed` 时无法初始化 | 去掉 Win32 owner/模态设置；尺寸与居中在 `InitializeWindow`；WebView 初始即可见；XHR 经 P3 消息桥回源 | 平台提供等价窗口/WebView 能力，或改用原生 HYP 客户端 |

## 本地 fork 的位置

| 项 | 值 |
|---|---|
| fork 目录 | `/home/qie2035/projects/github/uno`、`/home/qie2035/projects/github/Windows`（子模块 `tooling`） |
| 分支 | 均为 `linux-fixes`；Uno 基于 `30034eef`（7.0.65），Windows 基于 `a6b4dc45`（8.2.251219） |
| 当前 commit | `forks.lock.json` 是唯一事实来源（Uno `eb9b7a7b`、Windows `ca03b890`、tooling `03dd4494`） |
| 构建 / 打包 | 各 fork 的 `build/linux-packages.sh`；本仓库 `tools/forks.sh sync` 取回 release 产物 |
| 真机日志 | `docs/linux-port/logs/webres-2026-12-07.log`（拦截链路）、`logs/install-2026-12-07.log`（安装阶段） |
