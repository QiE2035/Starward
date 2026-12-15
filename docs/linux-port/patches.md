# 依赖补丁台账

> **唯一职责**：每一处 fork / patch / 临时 shim 的动机、位置、影响面与跟随上游的方式。
> **不负责**：功能设计与验收（见 `requirements.md` / `acceptance-table.md`）。
> 更新时机：新增、撤销或升级任意一处补丁时。

规则见 `AGENTS.md` 的「fork 即用，PR 顺带」：依赖有缺口就补依赖本身，不在应用层绕路；每处补丁必须记账；临时垫片必须挂上游 issue 编号。

依赖指 Uno、Tmds.DBus、Silk.NET 这类第三方；Starward 自身服务层的问题记 `status.md` 的阻塞表。

## 状态说明

| 标记 | 含义 |
|---|---|
| 待补 | 缺口已核实，补丁未写 |
| 补丁中 | 补丁已写、未编译/未接入 |
| 已接入 | 项目引用本地构建的包，行为已用应用验证 |
| 已上游 | 上游已合并，本地补丁可以删 |

## 补丁的权威形态（2026-12-09）

补丁分三类，各自的"权威形态"不同；本仓库只保留**记录**，不保留实现工具：

| 类别 | 例子 | 权威形态（最终） | 现在 |
|---|---|---|---|
| 源码补丁 | P1、P3–P12、P18、P19–P21、P23–P34 | fork 分支上的 commit（`~/projects/github/uno`、tk 的 fork 等） | 已符合；2026-12-13 起 `docs/linux-port/uno-patches/` 已删除，复现只看 fork commit |
| 构建期 IL 补丁 | P13（`Matrix5x4` 可见性）、P15（Behaviors 基类）、P22（CommunityToolkit Segmented 的调用点） | 迁进 fork 仓库的构建脚本（`ilpatch` 随 P6 移出本仓库，只留用法与参数记录） | 仍在 `tools/ilpatch` + `tools/patch-*.sh` |
| 临时 shim | P14（`Uno` 门面程序集）、P28（`Uno.UI.Toolkit` 假程序集） | 由依赖侧修掉：P28 改 CommunityToolkit 的 Uno 资产；P14 随 single-project 化后重新评估（Uno 7 的引用面已变） | 仍在 `tools/mkfacade`、`tools/uno-ui-toolkit-shim` |

跟随上游升级时按类别处理：源码补丁 rebase；IL 补丁重跑并核对目标偏移/类型名；shim 优先争取删掉。

## 台账

| 编号 | 依赖与版本 | 缺口（证据） | 补丁位置 | 状态 |
|---|---|---|---|---|
| P1 | Uno.UI 7.0.65 | `CoreWebView2Environment.CreateWebResourceResponse(...)` 无条件 `throw`（反编译 `uno.winui/7.0.65/lib/net11.0/Uno.UI.dll`：`Microsoft/Web/WebView2/Core/CoreWebView2Environment.cs:173-176`） | Uno 源 `src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2Environment.cs`（改真实实现）+ 新增 `src/Uno.UI/UI/Xaml/Controls/WebView/Core/NativeWebResourceResponse.cs` | 已接入（登录页每个 `.js`/`.css` 都由它合成响应，真机渲染完整） |
| P2 | — | 原判「`ISupportsWebResourceRequested` internal 导致 provider 无法实现」**不成立**：`src/Uno.UI/AssemblyInfo.cs:19` 已有 `[assembly: InternalsVisibleTo("Uno.UI.WebView.X11")]`，provider 直接实现即可 | 无需改动 | 已取消（勘误） |
| P3 | Uno.UI.WebView.X11 7.0.65 | provider 没有 `WebResourceRequested` / `AddWebResourceRequestedFilter`（反编译只有 `WebMessageReceived`、`ExecuteScriptAsync`；7.2.0-dev.5 同样没有） | 新增 `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebResourceRequested.cs`：回环端点用**主机名**承载原始站点（`<host>.localhost:port`，`*.localhost` 解析到 `::1`，`http://*:port/` 监听），过滤器 → 事件 → 响应/透传 | 已接入（真机：文档 `https://example.com/ [Document]`、绝对路径子资源 `https://example.com/s.js [Script]` 均正确还原；**合成响应已闭环**，见 P3 收尾） |
| P4 | Uno 的 Skia/X11 宿主 | NVIDIA 下 WebKitGTK DMABUF 渲染白屏（`Failed to create GBM buffer of size …`） | **不需要改 Uno**：开关必须在 WebKit 的 GL 初始化之前进入进程环境，而那一刻仍在应用进程内 —— 用 `libc setenv` 直接写 C 环境（`src/Starward.Linux/Interop/WebViewEnvironment.cs` 的 `NativeWriter`），不再自重启 | 已闭环，见下条 |
| P5 | Uno（AppLifecycle） | `RedirectActivationToAsync` 原本是空实现，`FindOrRegisterForKey` 永远返回当前实例（等价于没有单实例） | 在 Uno 里实现跨进程转发：`src/Uno.WinRT/Microsoft/Windows/AppLifecycle/AppInstance.Redirection.cs` —— 每个 key 一个 Unix 域套接字（`$XDG_RUNTIME_DIR/uno-appinstance/<key>.sock`），先 `Connect` 成功即「已有实例」、失败则 `Bind`+`Listen` 成为属主；属主用后台 accept 循环收 JSON 行（`kind`/`commandLine`/`uri`）并触发 `Activated`；`UnregisterKey()` 关监听并删套接字 | 已闭环，见下条 |
| P6 | Uno（Windows.Graphics.Capture） | **平台级 API 形状绑定 D3D，不是可填的实现缺口**。证据：`src/Uno.WinRT/Generated/3.0.0.0/Windows.Graphics.Capture/Direct3D11CaptureFrame.cs:27` 的 `Surface` 返回 `Windows.Graphics.DirectX.Direct3D11.IDirect3DSurface`（D3D11 纹理面，Uno 无 D3D 层），`:31` 抛 `ApiInformation.CreateNotImplementedException`；`GraphicsCapturePicker.cs` 25 行全桩；`GraphicsCaptureItem` 的 `TryCreateFromWindowId(WindowId)` 语义即 HWND | 不收编：填它等于发明一个假的 `IDirect3DSurface` | **结案（平台差异）**。应用侧 `src/Starward.Linux/Capture/ScreenshotPortal.cs` 走 `org.freedesktop.portal.Screenshot` 是契约层的正确等价物，功能 17 验收 ✅ |
| P7 | Tmds.DBus | **不是垫片，账记错了**。`src/Starward.Linux/Starward.Linux.csproj:20` 引用的是 `Tmds.DBus.Protocol 0.95.2` —— 同项目当前 API（nuspec："Modern, low-level, high-performance D-Bus library for .NET that is NativeAOT compatible"），它本来就要求实现 `IPathMethodHandler` 自己写编解码；`Tmds.DBus 0.21.2` 是旧的 codegen 包（`RegisterObjectAsync` + 生成的导出对象），也是当初 `Properties.GetAll` 报 `UnknownMethod` 的那条路 | 无需 fork；`status-notifier` 那份手写实现就是该库的正常用法 | **结案（非垫片）**，`m0-desktop.md` 的旧表述一并更正 |
| P8 | Uno（Launcher） | `LaunchFolderAsync`（两个重载）在生成代码里无条件 throw（`src/Uno.WinRT/Generated/3.0.0.0/Windows.System/Launcher.cs:104-113`），只有 `LaunchUriAsync` 有 Skia 实现 | 不阻塞：`LaunchUriAsync(new Uri(path))` 走 `file://`，xdg-open 交默认文件管理器，行为等价 | 待裁决 |
| P9 | Uno.UI + Uno.UI.WebView.X11 7.0.65 | WebView2 的消息面在 Uno 上全是桩：`AddScriptToExecuteOnDocumentCreatedAsync`、`RemoveScriptToExecuteOnDocumentCreated`、`PostWebMessageAsJson`、`PostWebMessageAsString` 都 `throw`（`src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2.cs`），provider 只注册了 WebKit 的脚本消息处理器 `unoWebView`，**没有 `window.chrome.webview`**，于是照 Edge 写的页面（米哈游登录 bundle）一个消息也发不出来 | Uno 源：新增 `src/Uno.UI/UI/Xaml/Controls/WebView/Native/ISupportsWebMessageApi.cs`（能力接口，避免改 `INativeWebView` 打破 Android/Wasm 实现）+ `CoreWebView2` 手写四个成员并删生成桩；provider 新增 `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebMessageApi.cs` —— 文档起始注入 `chrome.webview` shim（`postMessage` → `webkit.messageHandlers.unoWebView`，`addEventListener('message')` ← `__dispatch`），`PostWebMessage` 反过来调用 `__dispatch` | 已接入（真机回环：页面 `postMessage` 到宿主、宿主 `PostWebMessageAsJson` 回页面，截图 `screenshots/webview-message.png`；登录 bundle 自己用上 `HYPClient`/`CefViewQuery` 并渲出深色登录框，`screenshots/hyp-login-host.png`） |
| P10 | Uno.UI + Uno.UI.WebView.X11 7.0.65 | `CoreWebView2.WebResourceResponseReceived` 在 Uno 上整个缺失（生成代码只有空壳，provider 无从上报），而米哈游登录要读页面 `POST /account/login` 的响应体才能拿 stoken | Uno 源：新增 `ISupportsWebResourceResponseReceived.cs`（`WebResourceResponseInfo` record + 能力接口）与 `CoreWebView2WebResourceResponseReceived.cs`（视图带 `StatusCode`/`ReasonPhrase`/`Headers`/`GetContentAsync`，args 的 `Request` 用观察到的 URI/Method）；`CoreWebView2` 手写事件，首个订阅者打开捕获。provider 新增 `X11NativeWebView.WebResourceResponseCapture.cs`：WebKitGTK 拿不到响应体（`WebKitWebResource` 只给 URI/头，data 信号无托管封装），改为在文档起始注入脚本包装页面自己的 `fetch` 与 `XMLHttpRequest`，把 status/headers/body（base64，上限 512KB）经 `unoWebView` 消息通道回传，命中 `__uno_response` 的消息不再转发给应用的 `WebMessageReceived` | 已接入（真机回环页 fetch + XHR 两条都上报 200 与 25 字节体；HYP 登录页运行时也能上报，被页面取消的请求 status=0 一律丢弃） |
| P11 | Uno.UI.SourceGenerators 7.0.65 | Uno XAML 生成器不认 `{x:Null}`：`Prop="{x:Null}"` 报「NullExtension could not be found」，`x:Bind` 参数里的 `x:Null` 让整页失败 | `src/SourceGenerators/.../XamlFileGenerator.cs`（`BuildExtendedProperties` 跳过、`BuildLiteralPropertiesWithFilter` 直接写 `null`）、`XBindExpressionParser.PathRewrite.cs`（空参数剔除、`x:Null`→`null`） | 已接入（fork `eed0171f`，补丁 保留在 fork 分支的对应 commit（见下表「改动位置」））；`ShiyuDefensePage` 仍有 1 处未解 |
| P12 | Uno.UI.SourceGenerators 7.0.65 | x:Bind 实参里的字面量原样写进生成代码，字符串里的 `\` 变成非法转义（`DailyNoteButton.xaml:483` 的 `HH\:mm`） | Uno（`XBindExpressionParser.EscapeLiteral`） | 已接入 | fork `df3e7962`；补丁 保留在 fork 分支的对应 commit；投放方式见下 |
| P13 | `Microsoft.Graphics.Canvas.Effects.Matrix5x4` 在发布包里是 `internal`，上游 3 处使用点无法编译 | Uno 打包产物（IL 可见性，非源码） | 已接入 | `tools/ilpatch` + `tools/patch-uno-matrix5x4.sh`：把类型与成员改 `public`，原件留 `.upstream`；重建环境后重跑一次即可；fork 源码改 `public` 的路线作废（单件替换让整次编译退回 WinRT 投影，311 错） |
| P14 | Uno 7.0.65 程序集布局 | Uno 7 不再发布名为 `Uno` 的门面程序集，而 CommunityToolkit 8.2 的 `net9.0` 口味与 Behaviors 仍是按它编译的 | `tools/make-uno-facade.sh` 生成类型转发门面 `src/Starward/facade/Uno.dll`（7004 个 `ExportedType` 转发到 `Uno.UI`/`Uno.WinRT`/`Uno.UI.Dispatching`/`Uno.Xaml`/`Uno.UI.Composition*`），`tools/make-uno-facade.sh` 可重建 | 已接入 |
| P15 | Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI | `Behavior`/`TriggerAction` 基类是 `System.Object`，与 Uno 自己的 XAML 生成器（写入 `DependencyObjectCollection<DependencyObject>`）不自洽 | `tools/patch-interactivity.sh`：IL 重挂基类到 `Microsoft.UI.Xaml.DependencyObject` | 已接入 |
| P16 | Uno.UI XAML 生成器 | 在 `Features/Widget/PointsPanel.xaml` 上抛 `Sequence contains more than one matching element` | 待定位（生成器源码 `XamlFileGenerator.cs:1041`） | 待补 |
| P17 | CommunityToolkit.WinUI.Extensions | 原目的：让 `AttachedDropShadow` 能进 `DependencyObject` 位置。**已撤销**——`AttachedShadowBase` 引用的 `IDependencyObjectStoreProvider`/`DependencyObjectStore` 在 Uno 7 已被删除，重挂基类后运行时仍 `TypeLoadException`；改为按例外 E1 去掉上游两处 XAML 的文字阴影，补丁脚本 `tools/patch-toolkit-shadow.sh` 已删除（`ilpatch --rebase-type` 保留备用） | — | 已撤销（2026-12-08） |
| P18 | Uno.UI.SourceGenerators 7.0.65 | x:Bind 实参里的负数被当成标识符解析：`{x:Bind local:ShiyuDefensePage.ElementWeaknessVisibility(IceWeakness, -1)}` 报 `UXAML0001: Invalid identifier character -`（`XBindExpressionParser.CoreParser.cs` 的 `ParseXBindArgument` 只认 `char.IsDigit(Current)`） | `src/SourceGenerators/Uno.UI.SourceGenerators/XamlGenerator/Utils/XBindExpressionParser.CoreParser.cs`（允许前导 `-`） | 已接入（fork `37281869`，补丁 保留在 fork 分支的对应 commit；生成器以 analyzer 形式投放，见下节） |
| P19 | Uno.WinRT 7.0.65 | `Microsoft.UI.Windowing.DisplayArea` 在 Skia 侧整块 `[Uno.NotImplemented]`：上游 6 处调用（`GameSettingPage.InitializeResolutionItem`、`BackgroundViewWindow:54`、`CutsceneResourceWindow:50`、`BBSWebBridgeWindow:88`、`SimulateInputTipsWindow:121`）一调即抛 `NotImplementedException` | `src/Uno.WinRT/Generated/3.0.0.0/Microsoft.UI.Windowing/DisplayArea.cs`（守卫去掉 `__SKIA__`）+ 新增 `src/Uno.WinRT/Microsoft/UI/Windowing/DisplayArea.cs`：单显示器模型，`Primary` 由 `DisplayInformation.GetOrCreateForWindowId(AppWindow.MainWindowId)` 的像素尺寸推导，`GetFromWindowId` 按窗口中心归属，`CreateWatcher()` 抛 `NotImplementedException` | 已接入（`tools/build-uno-fork.sh --package` 投放） |
| P20 | Uno.WinRT 7.0.65 | `Microsoft.Graphics.Display.DisplayInformation` / `DisplayAdvancedColorInfo` 同为 `[Uno.NotImplemented]` 生成桩：上游 `GameSettingPage:236` 的 `CreateForWindowId` 抛 `NotImplementedException`，被上游 `catch` 吞掉 → `InitializeGameSettingAsync` 断在分辨率与 HDR 之前，页面恒显示 0×0、全屏不勾选 | `src/Uno.WinRT/Generated/3.0.0.0/Microsoft.Graphics.Display/{DisplayInformation,DisplayAdvancedColorInfo}.cs`（守卫去掉 `__SKIA__`）+ 新增 `src/Uno.WinRT/Microsoft/Graphics/Display/{DisplayInformation,DisplayAdvancedColorInfo}.cs`：报 SDR（sRGB 原色、白点 80 nit、无 HDR 元数据），`AdvancedColorInfoChanged` 无事件源 | 已接入；语义是「本后端没有 HDR」而非占位 —— Linux HDR 直通归合成器，报不支持比假报支持正确 |
| P21 | Uno.UI.WebView.X11 7.0.65 | 回环供给页面后，页面里的绝对地址 API 变跨源，axios 报 `Network Error` | `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.WebResourceRequested.cs`（`ApplyCors`、`OPTIONS` 直接 204、转发时改写 `Origin`/`Referer`） | 已接入（fork `afd5327a`，补丁 保留在 fork 分支的对应 commit（见下表「改动位置」））；SMS 登录仍报网络异常，见 `status.md` 阻塞 |
| P22 | CommunityToolkit.WinUI.Controls.Segmented `8.2.251219`（Uno 资产 `lib/net9.0`） | 该资产编自 Uno 6：生成的 `DefaultSegmentedStyle` 把 `Background` setter 编成 `Property = FrameworkElement.BackgroundProperty`，而 Uno/WinUI 的 `FrameworkElement` 没有这个 DP（在 `Control`/`Panel`/`Border` 上）→ 首次取该样式即 `MissingMethodException: Method not found: '… FrameworkElement.get_BackgroundProperty()'`（`StygianOnslaughtPage` 首个撞上）。第二层：同一资产还把模板工厂委托编成 `Microsoft.UI.Xaml.FrameworkTemplateBuilder`（Uno 7 已移到 `Uno.UI.FrameworkTemplateBuilder`）→ `TypeLoadException` | `tools/patch-toolkit-segmented.sh`（`ilpatch --retarget-call` 改 10 处 `FrameworkElement.get_BackgroundProperty` → `Control.get_BackgroundProperty`；`--retarget-type` 把 `Microsoft.UI.Xaml.FrameworkTemplateBuilder` → `Uno.UI.FrameworkTemplateBuilder`）；原件留 `.upstream` | 已接入（`STARWARD_PROBE_PAGE=sweep` 里 `StygianOnslaughtPage` 渲染 819×512） |
| P23 | Uno.UI 7.0.65（fork） | `Pivot.SynchronizeSelectedItem()` 直接解引用 `_staticHeader`，而它只在 `OnApplyTemplate` 赋值；XAML 里声明 `PivotItem` 并设 `SelectedIndex` 时 `ItemCollectionChanged` 先到 → `NullReferenceException`（`GenshinBeyondGachaPage` 首个撞上） | fork `src/Uno.UI/UI/Xaml/Controls/Pivot/Pivot.cs`（方法开头 `if (_staticHeader is null) return;`，索引访问加 `Children.Count` 越界保护），补丁 保留在 fork 分支的对应 commit（见下表「改动位置」） | 已接入（fork `a0ac53c3`；`GenshinBeyondGachaPage` 渲染 819×512） |
| P24 | Uno.UI 7.0.65（fork） | `FrameworkTemplate`/`ControlTemplate`/`DataTemplate`/`ItemsPanelTemplate` 的 `(object? owner, FrameworkTemplateBuilder? factory)` 构造函数是 `internal`，第三方预编译 XAML 调用它即 `MethodAccessException`（WinUI 对应构造函数是公开的） | fork 同四个文件改 `public`，补丁 保留在 fork 分支的对应 commit（见下表「改动位置」） | 已接入（fork `a0ac53c3`；与 P22 一起让 `Segmented` 的模板能建起来） |
| P27 | Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI `3.0.3` | 3.0.3 的 `Microsoft.Xaml.Interactivity.dll` 引用 Uno 6 的 `Uno.UI.Toolkit`（Uno 7 已删）→ 默认构建启动即 `TypeInitializationException` | 钉到 `4.0.1`（首个不引用它的版本），app csproj | 已接入（默认构建正常启动） |
| P28 | CommunityToolkit.WinUI.* `8.2.251219`（上游 `src/Starward/Starward.csproj` 钉的版本） | 这组包的 Uno 资产编译时针对 Uno 6，`CommunityToolkit.WinUI.AnimationsRns.GlobalStaticResources.Initialize()` 调用 `Uno.UI.Toolkit.GlobalStaticResources`，而 Uno 7 把该类型移到了 `Uno.Toolkit.UI.GlobalStaticResources`（程序集 `Uno.Toolkit.WinUI`）→ 上游页面一进 XAML 初始化就 `FileNotFoundException: Uno.UI.Toolkit`。实测：6 个 CommunityToolkit 包的元数据里都引用 `Uno.UI.Toolkit`；`8.3.261203` 同样引用（我先前误判为 8.3 已去掉，那是 Windows 资产） | `tools/uno-ui-toolkit-shim/`：一个 AssemblyName 为 `Uno.UI.Toolkit`、`AssemblyVersion=255.255.255.255` 的小程序集，`Uno.UI.Toolkit.GlobalStaticResources` 的三个静态方法转发到 `Uno.Toolkit.UI.GlobalStaticResources`；app csproj 用 ProjectReference 引用 | 已接入（spike 构建启动成功，上游 `GameSettingPage` 完成导航与渲染） |
| P29 | `uno.winui.webview.x11` `7.0.65` | provider 的 `X11NativeWebView` 没实现 `ISupportsWebViewProfile`，而 `CoreWebView2.Profile` 是能力接口转发 → 上游 `CutsceneResourceWindow` / `UpdateWindow` / `ZZZGachaInfoWindow` 一设 `Profile.PreferredColorScheme` 就抛 `NotImplementedException`，被 `catch` 后 `Close()`，窗口一闪就关 | fork `src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.Profile.cs`（新文件，`ISupportsWebViewProfile`：空 profile 名、`ProfilePath` 取已有的 WebKit 数据目录、非 InPrivate、下载目录与 `PreferredColorScheme` 仅存值）；补丁原文 保留在 fork 分支的对应 commit（见下表「改动位置」）；该程序集在 fork 里以 **Release** 构建（已验证；Debug 自建件同样能渲染），投放 `lib/net11.0/` 与 bin，原件留 `.upstream` | 已接入（`CutsceneResourceWindow` 常驻、页面渲染；`PreferredColorScheme` 不驱动 WebKitGTK 的实际配色，属后端限制） |
| P30 | `uno.winrt` `7.0.65`（`Microsoft.UI.Windowing.AppWindow`） | `AppWindow.MoveAndResize(RectInt32[, DisplayArea])` 在 Skia 下是 `[Uno.NotImplemented]` 生成桩（`ApiInformation.TryRaiseNotImplemented`，空操作），而上游 `src/Starward/Features/WindowBase.cs:126-137 CenterInScreen` 只用这一个调用摆窗口 → 每个窗口都停在 X11 宿主默认尺寸（真机 kwin-mcp 读到 819×512 逻辑，上游要 1200×676 DIP） | fork `3ece144e`：生成件去掉 `__SKIA__` 守卫，`src/Uno.WinRT/Microsoft/UI/Windowing/AppWindow.cs` 里 `#if __SKIA__` 实现为 `Move` + `Resize`（X11 没有合并请求；单位是物理像素，与 `Resize` 一致）；补丁原文 保留在 fork 分支的对应 commit（见下表「改动位置」） | 已接入（配合 `WindowBase.CenterInScreen` 的延迟定位缝，窗口实测 1200×676 DIP / 1500×845 物理） |
| P31 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.FrameworkElement`） | CommunityToolkit 的 Segmented 样式在解析资源时取 `FrameworkElement.BackgroundProperty`，而 WinUI 把该成员声明在 `Control` 上 → Skia 下抛 `MissingMethodException: Method not found: "Microsoft.UI.Xaml.DependencyProperty Microsoft.UI.Xaml.FrameworkElement.get_BackgroundProperty()"`，凡是包含 Segmented 的页面（`GenshinBeyondGachaPage`、`StygianOnslaughtPage`）根本加载不出来 | fork `07aa7db3`：`src/Uno.UI/UI/Xaml/FrameworkElement.cs` 加 `public static DependencyProperty BackgroundProperty => Microsoft.UI.Xaml.Controls.Control.BackgroundProperty;`；`Control`/`Panel`/`Border`/`ContentPresenter`/`ItemsRepeater`/`ScrollPresenter` 六处声明补 `new` 消除 `CS0108` | 已接入（`tests/Starward.Tests/LinuxSmoke/FrameworkElementShimTests` 锁成员存在；两个页面要 HoYoLAB 登录才能真机打开，按 `R8.1` 未做端到端） |
| P32 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.Controls.SplitView`） | 模板的*打开*状态用 Storyboard 把 `LightDismissLayer` 的 `Visibility` 设为 `Visible`，而*关闭*状态（`ClosedCompactLeft` 等）只重设面板几何、不回收它；Storyboard 的值会留下来 → 面板关掉后那颗 `Fill="Transparent"` 的矩形仍然覆盖整个内容区并且可命中，把 Frame 里所有页面的 hover/click 全吃掉（左侧导航条在它之上，所以还能点）。真机症状：`NavigationView`（`PaneDisplayMode=LeftCompact`，`CompactOverlay`）只要面板展开过一次，之后 select 游戏进游戏页，内容区完全无 hover、无点击、Tab 也不进 | fork `3faed539`：`src/Uno.UI/UI/Xaml/Controls/SplitView/SplitView.cs` 新增 `UpdateLightDismissLayer()`（`Visible` + 可命中 = `IsPaneOpen && DisplayMode is Overlay or CompactOverlay`），在 `OnDisplayModeStateChanged` 末尾与重写的 `UpdateVisualState` 里各调一次 | 已接入（`tools/build-uno-fork.sh --package` 投放；真机 `安装游戏` 按钮 hover 像素由 `srgb(138,167,175)` 变 `srgb(148,174,182)`、点击弹出「选择安装路径」对话框） |
| P33 | `uno.winui` `7.0.65`（`Uno.WinUI.Graphics2DSK` / `Uno.UI.Composition.Skia`） | `SKCanvasElement.RenderOverride` 只给 `SKCanvas`，拿不到画布所属的 `GRContext` → 从外部渲染器（mpv）借来的 GL 纹理无法用 `SKImage.FromAdoptedTexture` 包成图像（没有上下文参数），把纹理画进 Skia 只能先拷回 CPU，零拷贝不成立 | fork `d742452a`：① 新增 `src/Uno.UI.Composition.Drawing/IGraphicsContextProvider.cs`（`object? GraphicsContext { get; }`）；② `SkiaDrawingFactory` 实现它，`GraphicsContext => _glContext`；③ `SKCanvasElement` 增加 `protected GRContext? RenderContext`（`SKCanvasVisual.Paint` 里由 `session.Session.Factory as IGraphicsContextProvider` 传入，try/finally 置空）；④ 新增 `IGraphicsContextCurrent`，`X11OpenGLGraphicsContext` 实现 `MakeCurrent()` 并在 paint 期间包一层作用域 | 已接入（`tools/build-uno-fork.sh --package` 投放；真机视频壁纸在 `SKCanvasElement` 上逐帧可见） |
| P34 | `uno.ui.runtime.x11` `7.0.65`（`X11OpenGLGraphicsContext`） | 外部渲染器在 paint 阶段取「当前上下文」时，`present()` 之外没有当前 drawable：有时完全没有上下文，有时绑着窗口的默认帧缓冲——后者对由另一个 visual 创建的 context 不是完整 FBO，`glGetString(GL_VERSION)` 返回 NULL，mpv 判定 `OpenGL not initialized` / `not supported`，建不出渲染上下文 | fork `d4f1620a`：`MakeCurrent()` 改成公开的「绑定 + 返回还原作用域」；新增 `MakeCurrentExternal()` → `EnsureExternalPbuffer()` 建 pbuffer 并 `glXMakeCurrent`，失败回落 `MakeCurrentRaw()`（窗口）。`glXChooseFBConfig` 的每个 config 都要试：pbuffer 与 context 的 FBConfig 不匹配时 `glXMakeCurrent` **静默失败**，所以逐个 `glXCreatePbuffer` + `glXMakeCurrent`，第一个成功即采用 | 已接入（真机 `mpv: render context creation failed` 归零，纹理有内容；`XLock` 与 `present()` 同一把锁，避免另一轮 UI 循环释放上下文时抢绑） |
| P35 | `uno.ui.runtime.x11` `7.0.65`（`X11OpenGLGraphicsContext`） | UI 线程 paint 阶段 `MakeCurrent()`（mpv 外部渲染器要绑定 GL 上下文）与 X11RenderThread 的 `AcquireRenderTarget`..`Present` 并发操作同一个 GLX 上下文：GLX 上下文同一时刻只能在一个线程上为当前，`glXMakeCurrent` 会静默失败，外部渲染器就在「无上下文」状态下跑 GL 调用（曾表现为首帧槽创建全失败、画面抖动） | fork `16cbd47e`：`X11OpenGLGraphicsContext` 增加 `_glOwnerLock`，`AcquireRenderTarget()` 持有到 `Present()` 结束，`MakeCurrent()` 的绑定与返回的还原作用域全程持锁（`Monitor.Enter/Exit` + `X11Helper.XLock` 管 X 调用） | 已接入（`tools/build-uno-fork.sh --package` 投放；真机视频壁纸 40 s+ 稳定、无崩溃） |
| P36 | `uno.winui` `7.0.65`（`Microsoft.UI.Xaml.Controls.Primitives.ListViewItemPresenter`） | WinUI 的 `ListViewItemPresenter` 通过 `ContentMargin` 给列表项内容留出间距，Uno 的 `ListViewItem` 模板用 `ContentMargin="{TemplateBinding Padding}"` 传入该值，但 Uno 的 `ListViewItemPresenter` 继承 `ContentPresenter` 且完全忽略 `ContentMargin` → 游戏选择页顶部图标/列表项紧贴、没有间距 | fork `bee3021a`：`src/Uno.UI/UI/Xaml/Controls/Primitives/ListViewItemPresenter.cs` 在构造函数里 `RegisterPropertyChangedCallback(ContentMarginProperty, ...)`，把 `ContentMargin` 转发到 `ContentPresenter.Padding`（`ContentPresenter` 的 measure/arrange 已经正确处理 `Padding`） | 已接入（`tools/build-uno-fork.sh` 投放；真机复验待做） |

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

## 生成器补丁的投放方式

XAML 生成器以 analyzer 形式随 `uno.winui` 包发布，源码补丁要落到包目录才会生效：

```bash
cd ~/projects/github/uno
dotnet build src/SourceGenerators/Uno.UI.SourceGenerators/Uno.UI.SourceGenerators.csproj -c Release
cp src/SourceGenerators/Uno.UI.SourceGenerators/bin/Release/netstandard2.0/Uno.UI.SourceGenerators.dll \
   ~/.nuget/packages/uno.winui/7.0.65/analyzers/dotnet/cs/Uno.UI.SourceGenerators.dll
```

原件备份为同目录的 `Uno.UI.SourceGenerators.dll.upstream`。改完记得删 `src/Starward/obj` 再构建，否则生成器缓存不刷新。

## 各程序集的投放位置（改 fork 前先对号）

Uno 把不同职责拆在不同程序集、不同包里，改错地方等于没改（2026-12-08 踩过：改 X11 指针换算没生效）。

| 改的东西 | 程序集 | 包内位置 | 谁投放 |
|---|---|---|---|
| XAML 生成器 | `Uno.UI.SourceGenerators.dll` | `uno.winui/7.0.65/analyzers/dotnet/cs/` | 手拷，见上节 |
| XAML/控件/WebView 宿主 | `Uno.UI.dll` | `uno.winui/7.0.65/lib/net11.0/` | `tools/build-uno-fork.sh --package` |
| `AppInstance`、WinRT 投影与生成桩（`DisplayArea` 等） | `Uno.WinRT.dll` + `uno-runtime/net11.0/generic/` | `uno.winrt/7.0.65/` | 同上 |
| **X11 后端子集：指针/键盘输入、XamlRoot 宿主、窗口** | `Uno.UI.Runtime.X11.dll` | `uno.winui.runtime.x11/7.0.65/lib/net11.0/` | 同上（2026-12-08 补进脚本） |
| 合成层（`Matrix5x4` 可见性） | `Uno.UI.Composition.dll` | `uno.winui/7.0.65/lib/net11.0/` | 同上 + `tools/patch-uno-matrix5x4.sh` |

## 变更日志

- 2026-12-07 建立台账：核实 P1–P7 的证据行号，登记四条勘误。
- 2026-12-07 **P1 的适用边界收窄（重要）**：P1/P3 的「同源改写 + 本地供给」只在**页面不向真实源发起跨源 API 调用**时成立（整站反代、纯静态页面）。一旦页面以绝对地址调同域 API（HYP 登录页就是），回环 origin 会让 Cookie/Referer/安全上下文错位，页面报「网络请求异常」，补 CORS 头也救不回来。不要再把 P1 当作「WebView2 虚拟主机映射」的等价物；上游能力缺口的 issue 正文见 `webkitgtk-issue.md`。
- 2026-12-07 手柄改回依赖：新增 `SdlGamepads`（`Silk.NET.SDL 2.21.0`），删除 `InputDevices.cs`、`InputEventReader.cs`，`GamepadGuideService` 只把 `ControllerButtonGuide`/`Back`/`Misc1` 翻成和弦。真机日志 `gamepad reader started on SDL device 0 (Starward Virtual Pad)`。
- 2026-12-07 P8 登记；`OpenUriPortal` 删除，`SettingsPage`（2 处）与 `LauncherPage`（1 处）改回 `Windows.System.Launcher.LaunchUriAsync`，真机确认浏览器被拉起。
- 2026-12-07 P1/P3 落地：Uno 7.0.65 源码（本地 fork，见「本地 fork 的位置」）编译通过；`CreateWebResourceResponse` 改成真实实现（新增 `NativeWebResourceResponse`），X11 provider 新增 `X11NativeWebView.WebResourceRequested.cs`（回环 `HttpListener` 端点 + `AddWebResourceRequestedFilter` + `WebResourceRequested` 事件 + 未命中过滤器的请求透传）。P2 勘误撤销（IVT 已覆盖）。
  - 真机证据（覆盖 package 目录里的两个 dll、`STARWARD_PROBE=webview STARWARD_WEBRES=https://example.com/`）：`INF webres filter installed, navigating to https://example.com/` → `INF webres requested: https://example.com/ [Document]` → `INF webres requested: https://s.js/ [Document]`。**事件链路通**。
  - 已知缺口：相对子资源还原错（`s.js` 被当成主机名，`https://s.js/`），因为回环 URL 的路径前缀在 base 解析时丢了；重定向（`Location`）未改写回回环；`CreateWebResourceResponse` 分支未在真机执行到。
  - 补丁原文：fork 分支上的 commit（`git diff` 全量），新增文件就在该 commit 里。

- 2026-12-07 回环映射改为主机名承载：路径前缀方案在绝对路径子资源（`<script src=/s.js>`）上会丢主机（实测还原成 `https://s.js/`）。改成 `http://<host>.localhost:<port>/<path>` 后真机日志 `loopback /s.js -> https://example.com/s.js`、`webres requested: https://example.com/s.js [Script]`，还原正确。`*.localhost` 在本机解析到 `::1`（`getent hosts` 已验），监听用 `http://*:<port>/`。
  - 开放缺陷：应用在事件里 `e.Response = core.Environment.CreateWebResourceResponse(...)` 之后，provider 回读 `args.Response` 仍是 null（无异常、无 `handler threw` 日志），合成脚本没有替换页面自己的 `/s.js`，截图里看不到 marker。下一步要在 `CoreWebView2WebResourceRequestedEventArgs.Response` 的 setter 链上打点（`NativeResponseInterface` 是否被 cast 成 `INativeWebResourceResponse`）。

- **P3 收尾（2026-12-07）**：合成响应此前读回 null，根因不在 `WebResourceRequested` 本身，而在上一环 —— `CoreWebView2.Environment` 是 `[Uno.NotImplemented]` 的**能力探测**：`CoreWebView2.Properties.cs` 要求 `_nativeWebView is ISupportsWebViewEnvironmentInfo`，X11 provider 没有实现这个 internal 接口，于是 `Environment` 直接抛 `NotImplementedException: The member Environment is not implemented`。应用侧 catch 把异常吞进日志（`webres branch threw`），于是表现为"设了 Response 却读回 null"。
  - 修法按 Uno 自己的注释（该接口 remarks 写着"Kept as one interface while Win32 is the sole implementer; split it the moment a WebKit-based host wants the portable half"）：把 `ISupportsWebViewEnvironmentInfo` 拆成**可移植半**（`BrowserVersionString`、`UserDataFolder`）与新的 `ISupportsWebViewProcessInfo`（`FailureReportFolderPath`、`BrowserProcessId`、`GetProcessInfos`）；`CoreWebView2.Environment` 只探测可移植半，`BrowserProcessId`/`GetProcessInfos` 探测进程半；Win32 host 两个都实现；X11 provider 新增 `X11NativeWebView.Environment.cs` 实现可移植半（版本号取 `WebKit.Global.MajorVersion/MinorVersion/MicroVersion`，UserDataFolder 用 `$XDG_DATA_HOME/uno/webview`）。
  - 真机证据：`webres response created: False`（非 null）→ `webres assigned, readback=200 size=141` → provider `handler response for https://example.com/s.js: 200 content=141` → 页面顶部出现「WebResourceRequested 合成响应已生效」marker，截图 `docs/linux-port/webres-synthetic.png`。
  - 改动文件：`src/AddIns/Uno.UI.WebView.X11/X11NativeWebView.Environment.cs`、`NativeWebResourceResponse.cs`、`X11NativeWebView.WebResourceRequested.cs`（都在 fork 的对应 commit 里）。

- **2026-12-08 P19/P20 落地（spike-run 的关键两关）**：上游 `GameSettingPage` 在 Linux 上先显示 0×0、全屏不勾选，逐段加探针后定位到两处 Skia 侧桩：
  - `Microsoft.UI.Windowing.DisplayArea`（P19）—— `InitializeResolutionItem` 一调就抛 `NotImplementedException`，分辨率下拉因此为空；
  - `Microsoft.Graphics.Display.DisplayInformation.CreateForWindowId`（P20）—— 抛出的 `NotImplementedException` 被上游 `try/catch` 吞掉，`InitializeGameSettingAsync` 直接断在 hk4e 分支，页面永远停在初始值。
  - 两处都按「单显示器 + SDR」实现（Skia 后端拿不到每窗口色彩信息，Linux HDR 由合成器决定）。落地后真机：页面显示 `1920 × 1080`、全屏勾选、HDR 区域出现「当前显示器不支持 HDR」的 InfoBar，截图 `screenshots/upstream-game-setting.png`。
  - 投放提醒：`Uno.WinRT.dll` 的**运行时**资产在 `~/.nuget/packages/uno.winrt/7.0.65/uno-runtime/net11.0/generic/`，只改 `lib/net11.0/` 不会进 bin；`tools/build-uno-fork.sh --package` 已同时覆盖两处并保留 `.upstream`。
  - 台账整理：同一份表里原先散落着 P7/P8/P9/P10/P11/P12/P13/P14/P15/P16/P17 的重复行与错位行（还有一行把 P13 与 P8 粘在一起），已合并为按编号升序的单表；重复的 CORS 补丁改记 P21，`Matrix5x4` 的 fork 源码路线作废并在 P13 状态里注明。

## 本地 fork 的位置

Uno 的补丁不是靠文档描述、而是靠一份可构建的源码树支撑的，所以它必须落在不会被清掉的地方：

| 项 | 值 |
|---|---|
| fork 目录 | `/home/qie2035/projects/github/uno`（`origin` = `https://github.com/unoplatform/uno`） |
| 分支 | `starward-linux`，基于 tag/commit `30034eef`（7.0.65） |
| 提交 | 一补丁一提交，`git log --oneline starward-linux` 即台账；截至 2026-12-16 顶部是 `bee3021a`(P36) / `16cbd47e`(P35) / `d4f1620a`(P34) |
| 构建 + 投放 | `tools/build-uno-fork.sh`（加 `--package` 同时刷新 `~/.nuget/packages/uno.winui{,.webview.x11}/7.0.65/…`，原件留 `.upstream`） |
| 补丁原文 | fork 分支上的 commit（P1/P3/P4/P5 各自一条，`git diff` 全量即可复现） |
| 真机日志 | `docs/linux-port/logs/webres-2026-12-07.log`（拦截链路）、`logs/install-2026-12-07.log`（安装阶段） |

早期在 `/tmp/uno-fork` 里直接改源码是错的：`/tmp` 在重启后不保证存在，补丁会连同构建产物一起消失。现在源码树在项目目录下、改动已提交在 `starward-linux` 分支上；`docs/linux-port/uno-patches/` 的 diff 备份已于 2026-12-13 删除，复现只以 fork 分支为准。跟随上游的做法见上文「跟随上游的方式」。

- **P4 收尾（2026-12-07）**：此前把「`WEBKIT_DISABLE_DMABUF_RENDERER` 进程内设置无效」当成事实（该结论已被证伪，作废），据此加了「判定 NVIDIA → 带变量重启自己一次」。重测发现该结论只对 **`Environment.SetEnvironmentVariable`** 成立：托管层写的是运行时自己的环境副本，WebKit 读的是 C 环境。改为 `DllImport("libc") setenv` 后，进程内一次写入即可生效。
  - 真机（`env -u WEBKIT_DISABLE_DMABUF_RENDERER -u STARWARD_REEXEC`，即完全干净的环境）：`gbm=0` 条 GBM 报错，`STARWARD_PROBE=webview` 页面正常渲染，截图 `docs/linux-port/dmabuf-inprocess.png`。自重启（`STARWARD_REEXEC` 标记、`TryRestart`、重启后 argv 修补）全部删除。
  - 单测：`WebViewEnvironmentTests` 10 例（含 `The_default_writer_reaches_the_c_environment_that_webkit_reads` —— 写 `STARWARD_ENV_PROBE_*` 后用 `getenv` 读回，证明走的是 C 环境）。
  - 结论修正：这不是 Uno 宿主缺陷，P4 从「待补」改为「应用侧已正确实现，无需 fork」。

- **P5 收尾（2026-12-07）**：`FindOrRegisterForKey` 在 Linux/macOS 上真的判定了「已有实例」，`IsCurrent` 因此可以为 false；属主必须是**当前实例对象本身**（`_current`），否则 `Application.InvokeOnLaunched()` 里的 `NotifyLaunched()` 标记到的是另一个对象，随后到来的激活会被当成「启动激活」静默存下、不触发 `Activated`（这是本轮踩到的坑，已修）。
  - 真机：同一 `XDG_RUNTIME_DIR` 下先起 A，再起 B —— B 日志 `forwarded the activation to the running instance and exited` 且进程退出，A 日志 `activation received: Launch`，`$XDG_RUNTIME_DIR/uno-appinstance/Starward.Linux.sock` 存在。
  - 应用侧随之删除自建的 `src/Starward.Linux/Interop/SingleInstanceService.cs`（183 行 socket）与其 4 个单测，改回上游写法：`AppInstance.FindOrRegisterForKey("Starward.Linux")` → `!IsCurrent` 则 `RedirectActivationToAsync(...)` 后退出。
  - 投放注意：`AppInstance` 在 **`Uno.WinRT.dll`**（包 `uno.winrt`）里，不在 `Uno.UI.dll`；本地构建要用 **`Uno.WinRT.Generic.csproj`** 这个 flavor（`Reference` flavor 不含 `.skia.cs` 部分，缺 `CoreDispatcher.DispatchOverride` → 运行期 `MissingMethodException`）。`tools/build-uno-fork.sh` 已改成构建并投放 Generic。

- **P3/P4 收尾（2026-12-07）**：拦截实现里不再往 stderr 打每请求一行（改为 `LogLevel.Trace`，并只在启用时才格式化字符串）；`webview-resource-requested.patch` 已按最新 fork 重新导出（1051 行）。
  - 应用侧验证：`HypLoginPage` 导航真实源，`index.html`（923 B）/`vendors…js`（3.5 MB）/`main…js` 全部由 `WebResourceRequested` 从 `Assets/Web/hyp_cn` 供给，图片与登录 API 落到网络；`NoticesPage` 直接导航 `sdk.mihoyo.com` 亦完整渲染（`screenshots/hyp-login.png`、`screenshots/notices-page.png`）。
