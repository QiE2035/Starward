# 变更日志（历史归档）

> 归档文件：**不维护、不作为依据**。当前状态见 `../status.md`，需求与口径见 `../requirements.md`。
> 内容来源：原 `state.md` 的 §9「变更日志」及 2026-12-07 当天追加的分散段落，按原顺序保留。

## 9. 变更日志

### 2026-12-07（WebView2 消息面：补 Uno，不绕路）

- 缺口证据：`src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2.cs` 里 `AddScriptToExecuteOnDocumentCreatedAsync`、`RemoveScriptToExecuteOnDocumentCreated`、`PostWebMessageAsJson`、`PostWebMessageAsString` 全是 `[Uno.NotImplemented]` 桩；provider 只 `RegisterScriptMessageHandler("unoWebView")`，没有 `window.chrome.webview`。
- Uno 侧（fork 提交 `22fe568a`，台账 P9）：新增能力接口 `ISupportsWebMessageApi`（不改 `INativeWebView`，避免打破 Android/Wasm 实现）；`CoreWebView2` 手写四个成员并删掉生成桩；provider 新增 `X11NativeWebView.WebMessageApi.cs` —— 文档起始注入 `chrome.webview` shim（`postMessage` → `webkit.messageHandlers.unoWebView`，宿主 → 页面走 `__dispatch`），`AddScriptToExecuteOnDocumentCreated` 用 `UserScript` + 字典按 id 移除。
- 真机回环（截图 `screenshots/webview-message.png`）：页面 `shim: window.chrome.webview 已注入`，发送 `{"kind":"query","id":7,"action":"ping"}`，收到宿主回的 `{"kind":"resolve","id":7,"json":"pong"}`。
- 登录页接上游宿主脚本（截图 `screenshots/hyp-login-host.png`）：`src/Starward.Linux/Passport/hyp-login-host.js` 从 `src/Starward/Features/Passport/HypLoginWindow.xaml.cs` 的 `JsScript`（第 557–680 行）抽出为嵌入资源，`HypHostScript.Text` 读取；`HypLoginPage` 打开 `Settings.IsWebMessageEnabled`、`AddScriptToExecuteOnDocumentCreatedAsync`、`WebMessageReceived` 里实现 `query/getSettings`（回当前 UI 语言）与 `invoke/openInBrowser|exitApp`，其余 `invoke` 记 INFO 忽略。真机日志出现 `hyp login query getSettings -> {"language":"zh-CN"}`、`invoke trackBiz/notifyFEAppInfo/updateRoute`，**页面自己换成了深色登录框**（bundle 的 CSS 生效），说明 `HYPClient`/`CefViewQuery` 已被页面真正调用。
- 坑：`invoke` 的方法名在 `name` 字段（不是 `method`），照上游 `HandleHostInvoke` 读 `node["name"]`。
- 待办：`WebResourceResponseReceived`（上游靠它从 `/account/` 的 POST 响应里取 stoken）在 Uno 里仍是桩，属 P10 候选；真账号登录需要它。


### 2026-12-07（手柄改用 Silk.NET.SDL）

- 新增 `src/Starward.Linux/Gamepad/SdlGamepads.cs`：`SlidGamepad(Index, Name, IsController)` + `List()`/`Default()` + `BeginReading/EndReading`；SDL 负责设备发现、控制器映射与热插拔。
- 删除 `Gamepad/InputDevices.cs`（手写 `/proc/bus/input/devices` 解析 + key 位图编号）与 `Gamepad/InputEventReader.cs`（24 字节事件解码）；`GamepadGuideService` 构造不再要 event 节点，`Handle` 收 `GameControllerButton`（Guide→Guide 和弦，Back/Misc1→Share 和弦）。
- `VirtualKeyboard` 保留（uinput 是内核设施，SDL 无法在窗口外合成按键），事件记录长度改本地 `EventSize = 24`。
- 真机：`tools/virtual-gamepad.py` 起虚拟手柄后，`STARWARD_GAMEPAD=1` 的 `Sdl_reports_a_virtual_gamepad_as_a_controller` 通过；应用日志 `INF gamepad reader started on SDL device 0 (Starward Virtual Pad)`。
- 测试：`STARWARD_UINPUT=1` 的 uinput 往返用例改用 `EVIOCGNAME` 找节点（ioctl 号 `0x80504506`）；全量 **398 绿**。

### 2026-12-07（Launcher 改回依赖 + 依赖补丁台账）

- 新增 `docs/linux-port/patches.md`：依赖补丁台账，登记 P1–P8（Uno WebView 三处、DMABUF、AppLifecycle、Capture、Tmds、Launcher）与四条勘误。
- 删除 `src/Starward.Linux/Interop/OpenUriPortal.cs`；`SettingsPage.xaml.cs`（打开包页、打开数据目录）与 `LauncherPage.xaml.cs`（云游戏）改用 `Windows.System.Launcher.LaunchUriAsync`。理由：Uno 的 Skia 实现（`Launcher.skia.cs:23-31` + `LinuxLauncherExtension.skia.cs`）已覆盖，portal 属应用层绕路。
- 真机：`STARWARD_PROBE=cloud STARWARD_PROBE_CLOUD=1` → `INF opened the cloud game page https://ys.mihoyo.com/cloud/#/download`，msedge 进程 22 个；全量 403 测试绿。


### 2026-12-07 · 抽卡趋势折线图（功能 5 收尾项之一）

- `src/Starward.Linux/Gacha/GachaTrend.cs`：`GachaTrendSeries(int GachaType, IReadOnlyList<int> Days)`（`Total`/`Peak`）、`GachaTrend(DateOnly FirstDay, int Days, IReadOnlyList<GachaTrendSeries> Series)`、`GachaTrendBuilder.Collect(biz, uid, days = 30, today = null)`；SQL 用 `substr(Time, 1, 10)` 分天（`Time` 是 `yyyy-MM-dd HH:mm:ss` 文本，截断即日期），窗口默认 30 天、上限 366 天。**窗口长度必须存在 `GachaTrend.Days` 上**：没有记录时 `Series` 为空，原实现的 `Days => Series[0].Days.Count` 会塌成 0（测试当场抓到）。
- `src/Starward.Linux/Gacha/GachaTrendRenderer.cs`：720×360，一条线一个卡池（6 色轮转）、零点画点、峰值网格线标数、图例带总抽数、页脚注明数据来源；`ChartFonts` 由 `private` 改 `internal` 复用。第一版图例压在横轴上，`FooterHeight` 56→76 后分开。
- 账号卡加「趋势图」按钮（`OnTrendClick` → `TrendAsync`），写 `<data>/gacha-charts/<游戏>-<uid>-trend.png`，状态栏回显天数与总数；探针 `STARWARD_PROBE_TREND=1`。
- 测试 `tests/Starward.Tests/Gacha/GachaTrendTests.cs` 5 例（分天×分池、窗口外/别人的账号被忽略、无记录、上限 366 天、渲染像素对照）；`STARWARD_CHART_PREVIEW=1` 出 `docs/linux-port/gacha-trend.png`。真机（13 条 fixture，301/200 两池）出 `screenshots/gacha-trend-live.png`。

### 2026-12-07 · 星穹铁道卡池 id 导入保真（功能 5 的一项）

- 旧实现把 hkrpg 的 archive 反序列化成基类 `GachaLogItem`，`item is StarRailGachaItem` 恒为 false，`GachaId` 永远写 0（UIGF 4 里这个字段就是 `gacha_id`，上游 `UIGF4` 导入时缺了会直接抛错）。
- 修法：新增私有 `UigfStarRailArchive`（`List<StarRailGachaItem>`），`WriteStarRail` 直接从这里压平，`gacha_id` 落进 `StarRailGachaItem.GachaId`；文件没有该字段时依然是 0，读作"卡池未知"，不猜。
- 导出侧补回 `gacha_id`（只对 hkrpg 写，其它游戏的 item 不会多出这个键），这样"导入 → 导出"不再丢信息。
- 测试：`UigfImporterTests` 加 2 例（带 id 保真、缺字段为 0），`UigfExporterTests` 加 1 例（hkrpg 有 `gacha_id`、hk4e 没有）。

### 2026-12-07 · 第二窗口内的 WebView（功能 22 收口）

- 之前 ViewHost 只验证了"第二个窗口能显示同一页"，窗口里的 WebView 内容一直挂着。这次用 `STARWARD_PROBE=window-webview` 开一个 `SecondaryWindow` 装 `HypLoginPage`：SDK 页面在第二窗口里正常渲染（截图 `screenshots/second-window-webview.png`），说明 WebView host 不绑主窗口。
- 截图左上角同时出现 MangoHud 叠加层——宿主的 `MANGOHUD=1` 直接透传到了子进程，HUD 通路因此也顺带被证实。
- 功能 22 记 ✅。

### 2026-12-07 · 安装栈直接复用上游并跑通下载阶段（功能 7）

- 推翻旧结论：`Starward.GameInstall` **能在 Linux 上编译**（0 错；csproj 里 `EnableWindowsTargeting` 注释本就写着"Windows API 只做运行时守卫，库必须能在 Linux 构建"）。因此不再重写安装栈，改为 `ProjectReference` 直接托管。
- 新增 `src/Starward.Linux/GameInstall/GameInstallHost.cs`（DI 容器：`AddLogging` 桥到我们的 `Logger`、`AddHttpClient`、`AddFusionCache`、`AddStarwardGameInstall`，并把 FusionCache/HttpClient 的日志压到 Warning，否则每条缓存操作一行把管线日志埋掉）与 `InstallService.cs`（`InitializeAsync` / `StartAsync` / `PrepareAsync` / `Pause` / `Stop` / `Find` / `All`，`InstallSnapshot.Describe()` 生成进度行文本）。
- 三个集成坑（都曾让测试红）：`LauncherConfig` 无法由 GameId 推导，必须先 `UpdateLauncherClientMapAsync`；`HoYoPlayService` 是 **scoped**，建映射与读映射必须同一个 scope；`StartOrContinueTask` 在无 context 时**只返回 `Stop`、不执行**，要先 `CreateContextAsync`。
- 启动器页接上「安装到 + 安装/更新 + 暂停 + 停止 + 进度行」。**UI 线程上不能用 `GetAwaiter().GetResult()` 等初始化**（异步续体回不到 UI 线程 → 点了没反应、日志无 `install started`），改成 `async void` + `await`。
- 真机（2026-12-07，`STARWARD_PROBE=install`，目标 `<tmp>/inst-t/target`）：`install launcher map ready: jGHBHlcOq1, VYTpXlbWo8` → `install started for hk4e_cn` → `[PrepareStep] Prepare install task, path: /tmp/inst-t/target, audio: Chinese, category: CATEGORY_SCENARIO_FULL.` → `[GameChannelSdkStep] SDK resource is null, skip.` → `[ChunkInstallStep] Start downloading 2974 chunk files, network: 146431312377 bytes, storage: 150369157764 bytes.`，35 s 落盘 331 MB，进度行 `Downloading · 0.2% · 235.1 MiB/136.37 GiB`（截图 `screenshots/install-page.png`）。
- 卸载也接上了：`InstallService.UninstallAsync(game, installPath, screenshotPath?, screenshotBackupPath?)` 走上游 `UninstallGameRunner.UninstallGameAsync`（含"不许删盘根"的守卫），启动器页「卸载」按钮带确认对话框；`UninstallTests` 3 例（删干净/截图先备份到指定目录/目录不存在时报错不抛），并在应用进程里探针实测：`[GameInstallRunner] Start to uninstall game (hk4e_cn-1Z8W5NHUQb)` → `Finished` → 目录真的没了。
- 未做完：146 GB 全流程没跑（解包/校验/完整性修复/语音包/目录迁移/卸载都还没在 Linux 上验），因此行 7 仍记 🟡。

### 2026-12-07 · 游戏图标来自启动器 API（功能 3）

- 上游事实：图标不在安装包，也不在仓库里，只由启动器 API 的 `display.icon.url` 提供；`GameInfo : GameId`，`GameBiz` 是 `GameBiz` 类型不是字符串，图标在 `Display.Icon`。
- 新增 `src/Starward.Linux/Games/GameIconService.cs`：`PathFor(biz)` → `<data>/icons/<biz>.png`；`Cached(biz)`；`GetAsync(GameInfo)` 按 md5 旁车判新旧（API 多数图标不带 md5 → 回退用写入字节的 md5 作旁车）、临时文件 + `File.Move(overwrite)`、`HttpRequestException/TaskCanceledException/IOException` 只 WARN 返回旧值；`RefreshAllAsync(client)` 遍历 `GetGameInfoAsync()`；`HashAsync(path)`。
- 真机（`STARWARD_LIVE=1`）：五个游戏各下到 96×96 PNG（hk4e_cn 17,141 B / bh3_cn / hkrpg_cn / nap_cn / hyg_cn），`SKBitmap.Decode` 正常。
- 启动器详情区：`Border`(48×48 圆角) 包 `Image`，`ShowGameIconAsync(game)` 先取缓存、没有就现拉一次，并且**下载回来时再校验一次选中项仍是该游戏**；成功记 `INF showed the icon for <biz> (N bytes)`。截图 `docs/linux-port/launcher-icon.png`。
- 踩坑：Uno 的 `Image` 没有 `CornerRadius`（UXAML0001）→ 套 `Border`；`BitmapImage` 在 `Microsoft.UI.Xaml.Media.Imaging`，喂流用 `File.OpenRead(...).AsRandomAccessStream()`；测试里手写的一像素 PNG base64 解不出来（`SKBitmap.Decode` 返回 null）→ 改成用 SkiaSharp 现编码 2×2 PNG。

### 2026-12-07 · 虚拟手柄验证设备发现与事件解码（功能 12）

- 新增 `tools/virtual-gamepad.py`（`uv run --with evdev`，`UInput` 注册 `Starward Virtual Pad`，含 BTN_SOUTH/EAST/WEST/NORTH/TL/TR/SELECT/START 与 ABS_X/Y，注册 2 s 后按一次 BTN_SOUTH 再松开）。
- 新增 `tests/Starward.Tests/Gamepad/GamepadDeviceTests.cs`，`STARWARD_GAMEPAD=1` 门控：启 fixture → 10 s 内等 `InputDevices.Gamepads()` 出现该设备 → 直接 `Libc.open` 事件节点、`Libc.read` 24 字节记录、`InputEventReader.ReadAll` 解码 → 断言存在 `Type=Key Code=0x130 Value=1`。真机通过（15 s，含 fixture 启停）。
- 结论：`/proc/bus/input/devices` 解析、手柄判定、事件节点定位、`struct input_event` 解码四条链路都有真设备级证据；键盘回放仍只有单测层面的注册证据。

### 2026-12-07 · 云游戏入口真机验证（功能 2）

- 加探针 `STARWARD_PROBE=cloud` + `STARWARD_PROBE_CLOUD=1`：页面先带 `GameBiz.hk4e_cn` 导航（否则 `CurrentGameBiz` 为空、按钮回调直接 return），2.5 s 后直接调 `OnCloudGameClick`。
- 结果：`OpenUriPortal` 走 `org.freedesktop.portal.OpenURI` 成功，日志 `INF opened the cloud game page https://ys.mihoyo.com/cloud/#/download`；本机默认浏览器 `microsoft-edge.desktop`，进程里出现 `msedge`。功能 2 从 🟡 改 ✅（网页版；云客户端在 Linux 不存在，`/proc` 探测恒 false 是平台事实）。
- 顺手在成功路径补了一行 `Logger.Info`，此前只记失败。

### 2026-12-07 · 功能 11 收口口径
- 音频音量四键在 `GameSettingService.cs:20-23` 只有常量声明、无任何读写方法，取值语义（0–10 还是浮点）未知，故不实现——按项目纪律「不发明上游没有的行为」。
- 因此功能 11 剩余只有两项，都不由本机决定：HDR 亮度曲线要 jxrlib（未装）；界面内切换要在真实前缀下跑一次游戏（本机前缀是我为了读注册表拷进去的 AAGL 副本，没有对应客户端目录）。

## 2026-12-07 · 画面设置（功能 11 的第二组）

- 追加 HDR 开关：`WINDOWS_HDR_ON_h3132281285`（原神专有，1 开 / 0 关），值不存在时读作 null（`GetHdr`），界面按 `SupportsHdr` 显示勾选框、默认不勾。HDR 亮度曲线是另一个文件（jxr + `GetGenshinHDRLuminance`），不做。单测补 1 例（共 10 例，全量 **382 绿**）。

- `src/Starward.Linux/GameSetting/GraphicsSetting.cs`：键名照抄上游 `GameSettingService`——原神写 `Screenmanager Is Fullscreen mode_h3981298716` / `Screenmanager Resolution Width_h182942802` / `… Height_h2627697771` 三个 DWORD；星铁与绝区零共用后两个宽度键但全屏键是 `Screenmanager Fullscreen mode_h3630240806`（1 全屏 / 3 窗口），并各有一份 JSON blob（`GraphicsSettings_PCResolution_h431323223`、崩坏的 `GENERAL_DATA_V2_ScreenSettingData_h1916288658`）；星铁帧率在 `GraphicsSettings_Model_h2986158309` 的 `FPS` 字段，写它必须同时把 `GraphicsSettings_GraphicsQuality_h523255858` 置 0，否则游戏忽略。
- 启动器页新增「窗口 宽 × 高 全屏 (星铁帧率) 保存画面设置」，读不到前缀时置灰并提示先启动一次。
- 单测 `tests/Starward.Tests/GameSetting/GraphicsSettingTests.cs`（9 例，写→`Serialize()`→重新 `Parse()` 再读，覆盖原神三 DWORD、星铁 blob 优先与 1/3 映射、绝区零、空前缀、不支持的游戏、帧率缺省 60、写帧率清画质预设、保留 blob 其它键）；全量 **381 绿**。
- 真机（F36）：把 AAGL 的 1,543,004 字节 `user.reg` 放进 `prefixes/hk4e_cn/pfx/`，界面显示 `当前：1920 × 1080 · 全屏`；按保存写入 2560×1440 窗口后，文件里 `00000a00` / `000005a0` / `00000000` 三个值正确，`Software\miHoYo\原神` 之外的节（`空荧酒馆\Map`）未被动。截图 `docs/linux-port/launcher-graphics.png`。

## 2026-12-07 · 抽卡五星记录（垫抽）

- `src/Starward.Linux/Gacha/GachaPity.cs`：读某账号全部抽卡行，按 `(GachaType, Time, Id)` 升序分池遍历，每个五星记下「第几抽」，并给出该池均抽与当前垫抽（`CurrentPity`）。不跨池累计——保底只在单池内有意义。
- 页面 `Pages/GachaPage.xaml(.cs)`：账号卡新增「五星记录」按钮，点开在下方列出各池五星清单（时间、名称、第几抽）；账号卡改成上下两段布局，修掉文字被按钮挤掉尾字符的裁剪。
- 单测 `tests/Starward.Tests/Gacha/GachaPityTests.cs`（5 例：逐抽标注、尾部垫抽、分池隔离、账号隔离、空表）；全量 **372 绿**。
- 截图 `docs/linux-port/gacha-pity.png`（示例数据 8 条、两个池）。
- 口径：只统计数据库里已有的抽数，缺失的历史抽不补，所以第一个五星的「第几抽」是本地记录的相对值。

**2026-12-07**

**2026-12-07（游戏公告面板）**

- `Pages/NoticesPage.xaml(.cs)`：把官方 SDK 公告页（`GameNoticeClient.GetGameNoticeUrl` 生成的整条 URL）拆成 upstream + 相对路径，`LocalContentHost.StartProxy(upstream)` 起回环转发，WebView 指向 `127.0.0.1:<port>/hk4e/announcement/index.html?…`。有账号时把 uid 填进 query，没有就按 0（页面自己显示「暂无公告」）。
- `LocalContentHost` 两处改动：`StartCore` 拆出、`StartProxy` 纯转发；`RespondAsync` 在 `_contentRoot is null` 时直接转发——否则 Resolve 抛的异常被兜住、回 200 空体（curl 侧表现为 `200 0`）。
- 真机截图 `docs/linux-port/notices-page.png`（页面框架与外框都出来了）。全量单测 348 绿。

**2026-12-07（HYP 登录回调）**

- `src/Starward.Linux/Passport/HypLoginCallback.cs`：`HypLoginCallbackParser.IsCallback` / `Parse` → `HypLoginCallback(LoginTicket, TokenId, TokenType)`，`HasToken`。原先页面用 `uri.Contains("hyp-connect")` 判回调——页面自己的地址里就含这个词，第一次导航就会误判；现在只认自定义 scheme 前缀与服务回调前缀。
- 回调在页面里的落地：`HypLoginPage.OnNavigationStarting` 只做判定与报数，token 交换留给账号层；`ProbeCallback` 让无账号也能截到这条状态（`docs/linux-port/hyp-login-callback.png`）。
- 回归 `tests/Starward.Tests/Passport/HypLoginCallbackTests.cs`（6 例：scheme 形态、https 形态、页面自身 URL 不算、缺 ticket、percent 解码、fragment 形态）。全量单测 348 绿。

**2026-12-07（抽卡链接与同步）**

- 功能 5 的另一半：`src/Starward.Linux/Gacha/GachaUrlReader.cs` 从游戏目录的 CEF 缓存里取回上一次打开抽卡记录页时留下的 URL（按版本目录取最新、按字节找前缀、读到 NUL/引号为止），`src/Starward.Linux/Gacha/GachaFetchService.cs` 用 Core 的 `GenshinGachaClient`/`StarRailGachaClient`/`ZZZGachaClient` 逐类拉取，结果经 `UigfImporter.Save` 写进同一批表（Star Rail 保留 banner id）。页面新增「从游戏缓存读取链接」卡片，默认填当前游戏的 `~/Games/<gameId>`。
- 真机（F30）：读到 1800 字符的真实链接并发起请求，接口判 `authkey timeout`（缓存是 12-05 的），页面给出「在游戏内重新打开抽卡记录页」的提示——这条路径与"链接失效"分支都验证过了，**尚未拿到一条新记录**（本机没有新鲜 authkey）。
- 回归 `tests/Starward.Tests/Gacha/GachaFetchTests.cs`（7 例：缓存选新、字节截断、多次出现取最后、无缓存、整页入库、重复同步不增行、过期提示）。全量单测 342 绿。

**2026-12-07（托盘右键菜单）**

- 功能 22 ViewHost 的最后一块缺口补上：`src/Starward.Linux/Tray/DbusMenuHost.cs` 实现 `com.canonical.dbusmenu`（GetLayout / GetProperty / GetGroupProperties / Event / EventGroup / AboutToShow / AboutToShowGroup / Properties.Get+GetAll+Set / Introspect，Version=3）。菜单项由 `MenuItem(Id, Label, Action)` 描述，分隔符走 `MenuItem.Separator(id)`；`App.BuildTrayMenu()` 给出 8 行：打开 / 抽卡记录 / 战绩 / 运行环境 / 设置 / 退出。
- 两个致命坑都是同一个根因（F27、F28）：`MessageWriter` 是携带写偏移的 ref struct，交给辅助方法或回调就变成"写进副本、原 writer 只发表头"，daemon 校验不符后直接断连；`av` 里的节点还要先写 variant 签名。写法统一成"同一作用域写完正文"。
- 真机验收（F29）：真实会话总线上 `registered=True`，面板侧 `GetLayout` 能解出全部 8 行与中文标签；点「设置」跳转、点「退出」退出进程。截图 `screenshots/tray-menu-action.png`。
- 回归 `tests/Starward.Tests/Tray/DbusMenuHostTests.cs`（5 例，其中 3 例走真实总线，`STARWARD_DBUS=1` 门控）。全量单测 335 绿。

**2026-12-07（手柄按键）**

- 功能 12 GamepadControl 落地：Windows 那边是 GameInput + GameInput 运行时 + `H.InputSimulator`，这里换成"内核进、内核出"——`/proc/bus/input/devices` 找手柄、`/dev/input/eventN` 读事件、`/dev/uinput` 发按键，零依赖。文件：`src/Starward.Linux/Gamepad/{InputDevices,InputEventReader,VirtualKeyboard,GamepadGuideService,GamepadHost,Libc}.cs`。
- **实测坑 1（设备判定）**：`ydotoold virtual device`（我做注入用的守护进程建的那个）在按键位图里声明了**整个键盘+手柄区间**，只按"有 BTN_SOUTH/BTN_EAST"判定会把它当手柄接管。改成"有面键且**没有 KEY_A**"，并写了回归 `A_virtual_device_that_claims_every_key_is_not_a_gamepad`。
- **实测坑 2（读自己的虚拟设备）**：合成设备刚创建，会话里的 libinput 就会打开它并读走事件，我们的 `read` 只能拿到 `-1/EAGAIN`。所以"发一个键再从同一设备读回来"这种断言在活动会话里不可靠；改成用 `EVIOCGBIT(EV_KEY)`（evtest 同一手段）核对内核确实登记了该键码。
- **实测坑 3（阻塞读）**：event 节点上阻塞 `read` 永不返回（空闲时就挂着），必须 `O_NONBLOCK` + 轮询；`RandomAccess`/`pread` 对字符设备根本是另一个调用，不能用在事件流上。`Internal` 的 `Libc` 走 `LibraryImport`，测试项目要开 `AllowUnsafeBlocks`（生成代码用指针）。
- `GamepadSettings` 存 KVT 三行（`Gamepad.Enabled`/`GuideKeys`/`ShareKeys`），默认 `meta` / `print`；设置页「手柄」区显示检测到的设备名、两个组合键输入框和保存（截图 `screenshots/gamepad-settings.png`）。设备消失时 `GamepadHost.LastError` 记录原因，不再产生未观察的 Task 异常。
- 未验证：**真手柄**（本机没有）——按键到桌面是否被接受、Guide 是否真能唤出启动器。热插拔未做。
- 单测 330 绿。

**2026-12-07（语音语言）**

- 新增 `src/Starward.Linux/GameSetting/VoiceLanguageSetting.cs`：`VoiceLanguage{Chinese=0,English=1,Japanese=2,Korean=3}`、`IsSupported`、`KeyPath`（去掉 `HKEY_CURRENT_USER\` 前缀）、`Get`/`Set`（`WineRegistryFile`）。原神是 `GENERAL_DATA_h2389025596` 里的 `deviceVoiceLanguageType`（改写时保留其余 JSON 键），星铁是 `LanguageSettings_LocalAudioLanguage_h882585060` 的 `cn/en/jp/kr` 文本，绝区零两处都没有 → 明确不支持，不猜键名。
- 启动器页新增「语音语言」下拉：读 `prefixes/<gameId>/pfx/user.reg`；前缀不存在时提示"启动一次后再来设置"（截图 `screenshots/voice-language.png` 即此状态）；写入前用 `ProcessWatcher.IsRunningAsync` 拦住运行中的游戏（wine 退出时会整份重写 user.reg，会在它下面把改动吞掉）。
- **实测事实（2026-12-07，本机真 wine）**：用 dwproton 的 `files/bin/wine` 建临时前缀、往 `user.reg` 塞一条 400 字节**单行**逗号分隔 hex 值，`wine reg query` 原样读回（末尾标记 `TAILMARK` 的十六进制可见）——所以我们改写的二进制值不按 wine 的 `,\` 折行也不影响 wine 解析；字节级一致只在"不动该值"时成立。
- 单测 `VoiceLanguageSettingTests` 8 例：JSON 读、改写保留其余键、坏 JSON 兜底、星铁字符串、未知值返回 null、不支持的游戏、key path 跟渠道走、真实 1.5 MB AAGL 前缀改写后重解析（98 个节全部仍可取回 + 新值生效）。全量 312 绿。

**2026-12-07（安装/更新计划）**

- 新增 `src/Starward.Linux/GameInstall/GameInstallPlanner.cs`：`GameInstallPlan(GameBiz, InstalledVersion, TargetVersion, PredownloadVersion, DownloadBytes, InstallBytes, DiskFreeBytes, IsPatch)` + `IsFreshInstall`/`IsUpToDate`/`IsInstalledNewer`/`HasPredownload`/`EnoughSpace`/`Describe()`/`Compare()`。数据源是 `HoYoPlayClient.GetGamePackageAsync` + 本地 `config.ini` 的 `game_version`；有匹配 `RequiredClientVersion` 的补丁就用补丁，否则完整包。
- **新事实（本机实测，2026-12-07）**：国服官方包信息里 原神 = 5.5.0、绝区零 = 3.2.0，而本机 `~/Games` 的客户端写的是 7.2.0 / 3.4.0 —— **渠道客户端（B 服）与官方包的版本号不是同一套编号**。因此计划里加了 `IsInstalledNewer`，本地更新时报「本地 X 高于官方 Y（渠道客户端），不在这条路径更新」，不把用户引向降级。截图 `screenshots/install-plan.png`。
- `Starward.GameInstall`（上游）**不能直接引用**：`net11.0` 但用了 `Vanara.PInvoke`，Linux 跑不了；Sophon 下载/校验/解包只能重写，已列入验收表第 7 行缺口。
- 启动器页详情区加「检查更新」+ 结果文本；`GameId.FromGameBiz(new GameBiz(...))` 拿到真正的 store id（现造 id 会得到「服务端没有 … 的安装包信息」）。
- 单测 `GameInstallPlannerTests` 13 例（含 `STARWARD_LIVE=1` 门控真机拉包，实测 40 GiB 级完整包）；全量 304 绿。

**2026-12-07（战绩页）**

- 新增 `src/Starward.Linux/GameRecord/GameRecordService.cs`：三游戏的「角色列表 + 实时便笺」，走 `Starward.Core.GameRecord` 的 Hyperion（国服/B 服）与 Hoyolab（国际服）客户端；设备指纹存 KVT `GameRecord.DeviceInfo`，损坏时重随机；`miHoYoApiException` 统一包成 `GameRecordException`，消息用 API 原文（先前重复追加 `(-100)` 已修）。
- 新增 `src/Starward.LinuxApp/Pages/GameRecordPage.xaml(.cs)`：Cookie 输入 → 角色列表（昵称/等级/区服/UID）→ 便笺（三游戏各自字段），导航「战绩」入口 + `STARWARD_PROBE=record`（配 `STARWARD_PROBE_COOKIE`）。
- 单测 `GameRecordServiceTests` 11 例，其中 `STARWARD_RECORD=1` 门控的真机用例证明 Cookie 头 + 设备指纹 + 错误映射整条链路可用（无效 Cookie 得到 `(-100)`）；全量 291 绿。截图 `screenshots/game-record.png`。
- 缺口（写进验收表第 10 行）：真实账号下的角色列表/便笺未跑；深境螺旋/模拟宇宙/式舆等分栏详情未迁。

- **抽卡统计图（功能 5 的第二半）**：`src/Starward.Linux/Gacha/GachaStatistics.cs`（`GachaBucket(Uid, GachaType, Total, FiveStar, FourStar)` + `PullsPerFiveStar`、`GachaSummary.Buckets/Uids/Total/ForUid`、`GachaStatistics.TableFor(GameBiz)`/`Collect(GameBiz|string table, uids?)`，SQL 里 `CAST(GachaType AS INTEGER)` 分组、`CAST(RankType AS INTEGER) >= 5` 记五星——导入器把 rank_type 存成文本，不能靠隐式亲和力）+ `src/Starward.Linux/Gacha/GachaChartRenderer.cs`（720 宽横向条形图，Skia 重画；右侧预留 230px 放"抽数"和"五星 N · 均 X 抽"，否则长条会把两段文字压在一起——第一版就是这么翻车的）+ `GachaPoolName`（按 game 映射 100/200/301/302/400、1/2/11/12、1/2/3/5，未知 id 显示"N 号卡池"）。
  - 页面：`GachaPage` 每个账号行加「统计图」按钮（`Tag="{Binding}"` 传整行，`OnChartClick` → `ChartAsync`），图写 `<data>/Starward/gacha-charts/<游戏>-<uid>.png`，状态栏回显完整路径。应用内实测：导入 25 条 → 点按钮 → 生成 720×228 PNG（`docs/linux-port/gacha-chart-live.png`、页面 `screenshots/gacha-chart-page.png`）。
  - 单测 `tests/Starward.Tests/Gacha/GachaStatisticsTests.cs` 7 例（分池计数、无五星时均抽为 null、多账号隔离、图有/无条形像素对照、卡池名映射与回退、未知游戏抛 `NotSupportedException`、`STARWARD_CHART_PREVIEW` 门控出图）。全量 **280 绿**。
  - 交互教训：Uno/XWayland 窗口上 **xdotool 合成的点击不生效**（点「统计图」没反应、无异常日志）；改用 kwin-mcp 的 EIS 点击（`session_connect` + `screenshot` 取 logical 坐标 + `mouse_click`）第一次点也是聚焦、第二次才真正触发。窗口尺寸用 `xdotool windowsize` 放大后 KWin 报告的 frame 仍是旧的，坐标要以 kwin-mcp 截图为准。
- **设置页补齐「数据与日志」**：路径展示（数据/日志/数据库）+ 打开数据目录 + 打开日志目录 + 备份数据库（`StarwardDatabase.BackupDatabase`，SQLite backup API，已有单测 `Backup_produces_an_openable_copy`）。打开目录走 portal `OpenUriPortal`（需要自建 `DBusConnection`，签名是 `(connection, uri, timeout?, ct)`，传 `new Uri(path).AbsoluteUri`）；portal 缺失只记 WARN，不弹错。
  - 无指针验证：`STARWARD_PROBE=settings` 现在除了检查更新与注册，还会 `SettingsScroll.ChangeView(null, double.MaxValue, null)` 滚到底，截图可见新分区（`screenshots/settings-data.png`）。
  - 修掉"当前版本：dev"：**Uno.Sdk 把三个版本特性生成器都关掉了**（`GenerateAssemblyVersionAttribute` / `FileVersion` / `InformationalVersion` = false，因为它打包时注入版本），所以 `<Version>` 写了也不进程序集。在 `Starward.LinuxApp.csproj` 里显式置 true，并把 `Version` 定为 `0.1.0`、`IncludeSourceRevisionInInformationalVersion=false`。启动日志现在有 `version=0.1.0.0` 可核。
- **WebView 闸门复验通过（wv-gate）**：`STARWARD_PROBE=webview` → 应用自检到 `WEBKIT_DISABLE_DMABUF_RENDERER` 缺失就把自己带该变量重启（`src/Starward.Linux/Interop/WebViewEnvironment.cs:16` 的 `DmaBufSwitch`），随后回环 HTTP（`127.0.0.1:40457`）供页、WebKitGTK 渲染：**中文正常、三色块正常、布局无裁切**，截图 `screenshots/webview-gate.png`。结论：不是宿主机缺陷，是 WebKitGTK 的 DMABUF 渲染器与本机 GPU 栈不兼容，用开关规避即可——**不需要 fork Uno host**（推翻早前"必须修 host"的判断）。
  - 判据边界：闸门证明的是"WebKitGTK 能在 Uno 的 Skia 窗口里正确显示内容"，不是"米哈游页面的脚本/网络请求都能跑"。真页面（登录、抽卡记录）还要逐页验。
- **HYP 登录页落地（功能 13 的一半）**：`src/Starward.LinuxApp/Pages/HypLoginPage.xaml(.cs)`，`STARWARD_PROBE=hyplogin` 可截。
  - 内容来源：`Starward.Assets 0.7.1` NuGet 里的 `Assets/Web/hyp_cn`（5.2 MB 签名 JS，Windows 版就是它），由 `LocalContentHost` 回环供给，不再依赖 `WebResourceRequested` 虚拟主机。
  - **关键突破：回环 HTTP + 反代 + 源改写**。`LocalContentHost.Start(root, upstream: "https://hyp-api.mihoyo.com")` 新增两份能力：①没有本地文件的路径原样反代到 upstream（`ProxyAsync`，逐跳头过滤）；②供给 `.html/.js/.css/.json` 时把 `upstream` 的 origin 字面替换成回环 origin。原因：bundle 里的 API 是**绝对地址** `https://hyp-api.mihoyo.com/hyp/hyp-connect/...`（`main_1_20_2_cn_*.js`），从 `127.0.0.1` 直连必然跨域失败——只反代不改写时页面报"网络请求异常"；改写后**登录页完整渲染**（游戏卡片、星布谷地、崩坏 art、预约角标），说明 API 数据已取回，截图 `screenshots/hyp-login.png`。
  - 回调：`schema=starward-hyp-login` 是页面自己的查询参数，**用 `uri.StartsWith("starward-hyp-login:")` 判**，不能用 `Contains`（首次导航就会误命中）。注：Uno 的 `WebView2` 控制级 `NavigationStarting` 事件存在，`args` 有 `Uri`（未验证有 `Cancel`，本轮没用到）。
  - 未验证：真正的账号登录→回调带 token 这一步没跑（需要账号）；`loginThirdparty` 第三方登录、`deviceFp` 真实性都没做，用的是占位值 `starward-linux`。
- **A4 已验证（B 服账号键名）**：真实 B 服前缀 `~/.local/share/anime-game-launcher/prefix/user.reg`（1,543,004 字节）里 `[Software\miHoYo\原神]` 同时存在两个会话块——`MIHOYOSDK_ADL_PROD_CN_h3123967166`（官服）与 **`MIHOYOSDK_ADL_PROD_CN_14_0_h4052138443`（B 服，渠道段进了键名）**。原实现只认官服名字 → B 服会读到官服会话。已改 `WineAccountRegistry.ResolveAdlName(section, biz)`：global 走 `_OVERSEA`；bilibili 优先 `MIHOYOSDK_ADL_PROD_CN_14_`，其次 CN 前缀，最后精确名；其余走 CN。实测 uid=501051152、sha 与 `_14_0_` 块一致、capture→apply 后 `Serialize()` 与原文逐字节相同。测试 `BilibiliAdlKeyTests`（3 例：B 服取渠道块、官服取官块、缺块回退）。
- **A2 已补证据**：`ProcessWatcherTests.IsRunningAsync_sees_a_live_process_that_belongs_to_the_prefix`——真起 `/bin/sleep 30` 带 `WINEPREFIX`，`IsRunningAsync(prefix)` 必须为真、相邻 prefix 必须为假。启动器 `LaunchAsync` 用它拒绝同 prefix 并发启动。
- **设置「启动与记录」+ 关闭到托盘**：`src/Starward.Linux/Settings/AppSettings.cs`（KVT 键 `Settings.*`，`PlayTimeDayStartHour` 0–23 默认 4、`CloseWindow` Exit/MinimizeToTray）。`MainWindow` 挂 `AppWindow.Closing`——托盘注册成功且选了最小化时才 `args.Cancel = true` + `Hide()`，否则放行关闭（没有托盘就再也叫不回来）。`App.TrayRegistered` + `TrayAvailabilityChanged` 事件解决"页面先于托盘注册完成"的时序问题（实测日志 `tray registered=True name=org.kde.StatusNotifierItem-199022-1`，截图 `screenshots/settings-behaviour.png`）。
- **游玩时长日切分**：`PlayTimeService.DayStartHour`（0–23，内部取负位移）——跨切分点的会话按日切片分配，与上游 `PlayTimeStatsDialog` 口径一致（上游 `+dayStartHour` 后再取日期，等价于我们的 `-hour`）。启动器加「游玩时长」摘要（总计 + 今日，读设置值）。
- **功能 7 GameInstall · 安装信息（只读）**：`src/Starward.Linux/Games/InstallPlanner.cs` —— `InstallArchive(Url, Md5, Size, DecompressedSize, IsAudio, Language)`、`InstallPlan(GameBiz, Version, Archives, DownloadBytes, RequiredBytes)`、`Build(GamePackage, GameBiz, includeAudio=false, preDownload=false)`（语音包默认排除；缺 `Major` 抛 `InvalidOperationException` 说明只能增量）、`FreeBytes(dir)`（向上找存在的父目录再问 `DriveInfo`）、`HasRoom(plan, dir, reserveBytes=512MB)`。启动器新增「安装信息」按钮：走 `CoreClientFactory.CreateHoYoPlayClient` → `GetGamePackageAsync` → 计划，真机实测原神 5.5.0 `8 个压缩包 / 下载 74.6 G / 解压 149.3 G / 剩余 430.2 G`（截图 `screenshots/install-plan.png`）。**只做元数据，不下载不落盘**；实际安装流水线（Sophon chunk 下载、断点续传、校验修复）仍是缺口。
- **云游戏（功能 2）落地**：`src/Starward.Linux/Games/CloudGameService.cs` —— `GetDownloadUrl(gameBiz)`（hk4e_cn/hk4e_global/nap_cn 三条，其余 null）、`IsRunning/FindProcessId` 扫 `/proc/*/comm` 按 15 字符前缀匹配（内核截断，云客户端名字都超 15 字符）。启动器按钮「云游戏」按游戏启停，点击走 portal `OpenURI` 打开网页；没有云端的游戏按钮置灰。7 例单测（三条 URL、三种无云端游戏、无云端游戏永不报运行中）。
- **顺手修的布局 bug**：切服/自助查询/独立窗口/云游戏四个按钮原本挤在 `ChannelText` 同一行，1024 宽窗口下最后两个被窗口右边缘裁掉（不是隐藏，是溢出）。改成标签下方 2×2 `Grid`，截图 `screenshots/cloud-game.png`。
  - 另加了探针能力：`STARWARD_PROBE=cloud` 复用启动器，`STARWARD_PROBE_OFFSET=<px>` 指定滚动位置（默认到底），否则看不到中部区块。
- **抽卡导入落地（功能 5 的一半）**：`src/Starward.Linux/Gacha/UigfImporter.cs` —— UIGF v4 四个品类（`hk4e`/`hkrpg`/`nap`/`hk4e_ugc`）写进本地四张表，`INSERT OR REPLACE` 按 `(uid,id)`，重复导入不增行、新文件纠正旧行。7 例单测（幂等/纠正/缺 uid 跳过/未知键忽略/非 JSON 报错/路径不存在）。
  - **UIGF 的事实**：uid 与 lang 挂在 archive 上、不在 item 上（第一版按 item 取 uid 过滤成 0 条，是测试抓出来的）；星穹铁道表多一列 `GachaId NOT NULL`，UIGF 没有这个字段，导入记 0 = "卡池未知"，写进页面说明。
  - `GachaPage` 从空壳换成「路径输入 + 导入 + 账号列表（按 uid 聚合，含五星数）」，app 内实测导入 3 条（截图 `screenshots/gacha-import.png`）；`STARWARD_PROBE=gacha` + `STARWARD_PROBE_UIGF` 可无指针复现。
  - **导出**：`src/Starward.Linux/Gacha/UigfExporter.cs` —— v4 输出（`info` 带 `export_timestamp`/`export_app`/`version=v4.2`），`id`/`gacha_type`/`uid` 一律写成字符串（各家解析器都这么吃），按时间倒序；支持只导指定 uid。4 例单测含**往返**（导出→清库→导入，记录与时间戳一致）。
  - 踩坑：Dapper 无法物化 `record`（`INTEGER` 是 Int64，与 `int` 构造参数不匹配，报 "parameterless default constructor or one matching signature"）→ 导出用的行类型改成可写 `class`。
  - 未做：抽卡链接读取（WebView 主线）、统计图。
- **22 ViewHost 多视图落地**：`src/Starward.LinuxApp/SecondaryWindow.cs` —— 一个 `Frame` 一个窗口，`Open(pageType, parameter, title)` 用**与窗口内导航完全相同的参数**，页面分不出被放进了哪个窗口。启动器新增「独立窗口」按钮；`STARWARD_PROBE=window` 自动开第二窗口。实测同一进程出现两个顶层窗口（`Starward`、`Starward · 原神`），第二个窗口独立渲染正常（截图 `screenshots/second-window.png`）。Uno 7 + X11 支持多 `Window`，这条以前没验证过。
  - 页面按导航参数预选游戏：`LauncherPage.LoadGames` 里按 `CurrentGameBiz` 找下标，独立窗口打开即定位到该游戏。
- **验收表建立**：`docs/linux-port/acceptance-table.md` —— 27 行（4 基类 + 23 功能），每行带证据与缺口，是唯一的完成度账本。首版盘点：✅15 / 🟡5 / ⛔6 / 🚫1；顺手纠正一处：`GachaPage` 只是空壳占位页（原审计写的"已有导入"不成立），Gacha 记为 ⛔。
- **功能 18 SelfQuery 落地**：`src/Starward.Linux/SelfQuery/SelfQueryService.cs` —— HTTP 半沿用上游 `SelfQueryClient`（`InitializeAsync(url, gameBiz)` 自己签名/重试/解析），本层只管本地半：分页取到不满一页为止、`INSERT OR REPLACE` 幂等入库、`all=true` 按 `yyyy-MM%` 删同月再写（服务器纠正过的记录才能替换旧值）。三游戏各自的 `Get*Uids` / `Get*QueryItemsNumSum` / `Update*QueryItemsAsync`；ZZZ 的 `PurchaseGift` 无金额，报记录条数。
  - 页面：`src/Starward.LinuxApp/Pages/SelfQueryPage.xaml(.cs)`，**不经过 WebView**——上游把入口藏在设备指纹登录后面，而这个接口只认页面给你的 url，所以直接给输入框。启动器页新增「自助查询」按钮，按当前游戏的 `GameBiz` 导航。`STARWARD_PROBE=selfquery` 可直达（截图 `screenshots/selfquery-page.png`）。
  - 单测 225 → **231 绿**（幂等、同月替换、加/减分离、ZZZ 礼包计数、三游戏互不串号）。新增用例必须挂 `[Collection("database")]`，否则与其它库用例并行改同一个 `StarwardDatabase.SetDatabase` 静态路径。
- **修 `dotnet app.dll` 启动时自重启丢参数**：`WebViewEnvironment.TryRestart` 原先一律 `ProcessPath + 参数`，用 `dotnet Starward.LinuxApp.dll` 启动时 `ProcessPath` 是 muxer，重启会变成 `dotnet` 裸调用（打印 usage 后退出）。现在识别 muxer，把程序集路径作为第一个参数带上；apphost 启动路径不变。
- **背景合成完成**：`src/Starward.Linux/Imaging/ImageEffects.cs`（`Blur` 降采样后模糊再放大、`CoverFill` 裁切填满、`Tint` 叠加、`TryDecodeFile`），预览 `docs/linux-port/background-blur.png`（1280×720 cover → σ45 降采样 6 → 35% 压暗 + 暗角）。
- **F28（GameSetting HDR 的新缺口）**：`GenshinHDRLuminanceSettingDialog` 依赖 `Assets/Image/Scene.jxr`、`UI.jxr`（JPEG XR，TIFF 封装 `II BC 01`）。实测 **Skia 解不出来**（`TryDecodeFile` 返回 null，`STARWARD_JXR=…` 门控测试为证）。处置：用官方仓库里的 `extra/jxrlib 1.4.7-1`（`JxrDecApp`）在构建期一次性转成 PNG 随包分发，运行期不需要解码器；该包本机未安装，装不装等指令。
- Windows 的 `CanvasDevice.DeviceLost` 在 Linux 无对应机制（进程内 Skia 无 GPU 设备丢失概念），背景视频路径不需要设备恢复逻辑。
- 单测 99 → **107 绿**。

- **Widget 卡片渲染完成（共享骨架）**：`WidgetCardRenderer.Render(WidgetCardSpec)` 输出 600×608（300×304 设计稿 2x），含封面裁切 + 纵向压暗、账号 chip（头像圆裁/首字占位、昵称省略号）、更新时间右对齐、体力区（数字 + `/上限` + 回复倒计时）、下方行面板；布局按游戏区分（zzz：X=12/W=576/pad 18 + 底部渐隐与近黑底板；其余 X=14/W=572/pad 24）。预览 `docs/linux-port/widget-skia.png`、`screenshots/widget-skia-zzz.png`。
  - **仍缺**：zzz 的 survey/active 特色块与 `zzz-letter` 水印、各游戏真实图标资源（现用圆点/菱形占位）。
- 单测 88 → **99 绿**（尺寸、面板压暗、字形像素、金色数值、封面 cover 裁切、缺图回退、三种布局、长昵称省略）。

- **截图链路打通**：`ScreenshotPortal`（`org.freedesktop.portal.Screenshot`，请求路径按规范由 unique name + handle_token 预计算，`Response` 信号读 `(u, a{sv})` → `uri`）、`ScreenshotService`（把 portal 落盘的文件移入 Starward 截图目录、生成 320 缩略图，非 0 响应码视为用户取消）。真机实测（2026-12-07）：非交互截图 **246–294 ms** 返回，`~/图片/Screenshot_20261207_*.png`，295,964 字节，随后归档并出缩略图。
- **F27**：XDG portal 在本机 KDE 上**不弹授权框**、非交互截图直接成功；portal 写入的是用户配置的本地化目录（中文系统为 `~/图片`），所以要靠返回的 `uri` 而不是猜路径。
- 单测 84 → **88 绿**（请求路径、`file://` 转路径、选项字典、服务归档与取消、时间戳命名）。

- **Skia 最小集落地**：`src/Starward.Linux/Imaging/Thumbnailer.cs`（缩放/裁剪/尺寸探测）、`ThumbnailCache.cs`（按路径+mtime+大小做键、临时文件写穿、按源失效）。10 个单测覆盖长边缩放、不放大小图、非图片字节、区域裁剪与越界、JPEG 质量、缓存复用与失效；全量 76 绿。
- **踩到一个 Skia 崩溃**：`SKCodec.Create(Stream)` / `SKBitmap.Decode(Stream)` 走托管流适配器时会读到 `Stream` 末尾之外，进程直接崩（`SKFrontBufferedManagedStream.OnPeek`）。改成读全量字节 → `SKData.CreateCopy` → `SKCodec/SKBitmap`，并把原因写进代码注释。

- **WebView 闸门通过**：`STARWARD_PROBE=webview` 在**不设任何环境变量**的干净环境下渲染正常（`screenshots/m0-webview-gate-pass.png`），DMABUF 开关在进程内由 `libc setenv` 生效（F26 更正）。
- **运行时层端到端通过**（F23）：`ProtonLauncher` 三件套真机拉起原神，`/proc` 归属判定工作正常。定位过程同时确认两个容易踩的坑：`waitforexitandrun` 常驻（F24）、首个进程是 `wineboot` 而非游戏（F25）。
- 给 `ProcessWatcher` 补 `WaitForAsync`（谓词等待）与 `WaitForQuietAsync`（有界静默等待），端到端用例不再依赖"游戏自己退出"才结束。
- 修 `WINEPREFIX` 尾斜杠导致的归属漏判（`Normalize` 统一 `TrimEnd('/')`）。

**2026-12-06**
- **A1 验证通过**：dwproton 直调即由 `steam.exe` 拉起，反作弊放行，游戏进到协议/登录层（F17）。证据 `screenshots/m1-genshin-agreement.png`。
- 新增 F18（B 服 CEF 弹窗不接受注入输入）、F19（prefix 333 MB 含 FSR4 组件）。
- A3 经用户裁定取消验证。
- 实测 dwproton 8 项（F1–F3、F5–F11），推翻"dwproton 内置 MangoHud"的旧结论。
- 建项目级 `AGENTS.md`（从全局文件迁出技术决策）。
- 产出功能面审计 `feature-audit.md`、界面规格 `ui-spec.md`、本交接文档 `state.md`。
- 对齐 `plan`：prefix 路径去区服维度、存储路径与代码一致、删除无出处的错误串、反作弊结论加证据分级、新增 §4.6 切服与 §5.5 WebView 主线。
- 撤回两处错误判断：切服需改三键（实为一键）、B→官需清理 SDK（实为无需）。
- 教训：`02134bc` 是在用户只说"先看看"时擅自提交的，已确认不应发生——提交必须由用户明确要求。

## 2026-12-07 · 战绩分栏（功能 10）

- 新增 `src/Starward.Linux/GameRecord/RecordReport.cs`：`RecordRow(Label,Value)`、`RecordBoard(Title,Period,Rows)` + `ForSpiralAbyss`/`ForForgottenHall`/`ForShiyuDefense`/`Empty`。纯函数，不需要 Cookie 就能测。
- `GameRecordService` 增 `GetSpiralAbyssAsync`/`GetForgottenHallAsync`/`GetShiyuDefenseAsync`，异常统一包成 `GameRecordException`。
- `GameRecordPage` 增「本期战绩」分栏（`BoardSection`/`BoardList`/`BoardStatus`），按游戏取对应接口；`STARWARD_PROBE_BOARDS=1` 渲染示例数据（带「不是真实战绩」说明）供无账号截图。
- 8 例夹具测试 `RecordReportTests`；截图 `docs/linux-port/game-record-boards.png`。
- 平台差异（F31）：Windows 用 Win2D 画曲线图，Linux 只把同一批数字摊成「标签/数值」行——读的是"打到几层、多少星、几次战斗"，列表能答，图表不能额外给出信息。
- 未验：真实 Cookie 下的三张面板（无账号）。深境螺旋排名只有角色 id，没有名字表，故只打数值。

## 2026-12-07 · 安装链路的两个内核原语（功能 7 前置）

- 新增 `src/Starward.Linux/Games/FileOps.cs`：`FreeBytes(path)`（不存在则向上找最近存在的祖先再读 `DriveInfo`）、`HasRoomFor(path, required, headroom)`、`TryLinkOrCopyAsync(source, destination)`（`link(2)` P/Invoke，失败退化为复制，返回是否真链接）。
- `GameInstallPlanner.FreeSpace` 改为委托 `FileOps.FreeBytes`，删掉重复实现；空路径仍返回 0。
- 6 例测试 `FileOpsTests`（链接共享 inode：删源后目标仍可读、目标已存在时被替换、源缺失先抛、未来目录按卷测量、剩余空间比较）。
- **F34（功能 7 的现状，已核到代码级）**：`Starward.GameInstall` 在本机 `net11.0` **能编译**（0 错误）。三处 `Kernel32.CreateHardLink` —— `Service/HardLinkService.cs:68`、`GameInstallRunner.cs:430`、`HotUpdate/GenshinHotUpdateStep.cs:173` —— **全部被文件系统类型判断挡住**（前两处 `DriveFormat is "NTFS" or "ReFS"` 才走链接，第三处在根目录相同且 NTFS/ReFS 时才尝试），本机 `/home` 是 **btrfs**，因此 `canHardLink` 恒为 false、直接走 `File.Copy`，**不会抛 `DllNotFoundException`**。
- **F35（由此产生的代价）**：非 NTFS/ReFS 上安装/打补丁不做硬链接复用——已有相同 MD5 的文件要整份复制（多占磁盘、多花 I/O），`GameFileDatabase` 也不会积累条目（`TryHardLinkAsync` 提前 return false）。这是性能与空间问题，不是功能阻塞。
- 未做：真实安装（原神 ~100GB / 崩坏3 ~20GB），受磁盘与带宽限制未启动；`DownloadService` 是 `internal` 且依赖 `IHttpClientFactory` + `ILogger`，要复用需先给出 `IServiceProvider` 装配。

## 2026-12-07 · 登录自启（功能 19 的一项）

- 新增 `src/Starward.Linux/Interop/AutostartRegistration.cs`：按 freedesktop 契约写 `$XDG_CONFIG_HOME/autostart/com.starward.linux.desktop`（`Exec=<exe> --minimized`、`X-GNOME-Autostart-enabled=true`），`Enable`/`Disable`/`IsEnabled`/`PointsAt`，权限 0600；不 spawn 任何进程。
- 设置页「启动与记录」加「登录时自动启动（隐藏窗口）」勾选 + 说明行；以 `dotnet` 宿主启动时拒绝写入并说明原因（那时 `Environment.ProcessPath` 是 muxer，写进去的自启项起不来）。
- 探针 `STARWARD_PROBE=settings` + `STARWARD_PROBE_AUTOSTART=1|0` 写完即用 shell 读文件核对。
- 真机（隔离 `XDG_CONFIG_HOME`）：文件内容 `Exec=/home/.../net11.0-desktop/Starward.LinuxApp --minimized`，权限 `-rw-------`。
- 5 例测试 `AutostartRegistrationTests`。

- **2026-12-07 DMABUF 开关改为进程内生效**：删除自重启整套机制（`ReexecMarker`/`ShouldReexec`/`TryRestart` 及其 argv 修补），`WebViewEnvironment.NativeWriter` 走 `libc setenv`；`WebViewEnvironmentTests` 10 例（含 C 环境读回断言）；真机干净环境 0 条 GBM 报错、WebView 页面正常渲染（`screenshots/dmabuf-inprocess.png`），全量 399 绿。

- **2026-12-07 单实例转发回到上游写法**：Uno 的 `AppInstance` 现在真的跨进程（Unix 域套接字，`<XDG_RUNTIME_DIR>/uno-appinstance/<key>.sock`）；应用侧删除自建 `SingleInstanceService`（183 行）与其测试，改回 `FindOrRegisterForKey("Starward.Linux")` + `RedirectActivationToAsync` 后退出。真机：B 转发后退出、A 记 `activation received: Launch`。坑：属主必须是 `AppInstance.GetCurrent()` 那个对象，否则 `NotifyLaunched()` 标在别处、转发来的激活不会触发 `Activated`；`AppInstance` 在 `Uno.WinRT.dll`，本地构建要用 `Uno.WinRT.Generic.csproj`（Reference flavor 缺 `DispatchOverride`，运行期 `MissingMethodException`）。全量 396 绿。

- **2026-12-07 两个页面回到真实源**：P3（`WebResourceRequested`）落地后，`HypLoginPage` 改成上游同形——导航 `https://hyp-api.mihoyo.com/index.html?...`，拦截里只把 `Assets/Web/hyp_cn` 下的 index/css/js 就地返回（`index.html` 923 B、`vendors…js` 3.5 MB 均来自磁盘），图片与 API 交给网络；`NoticesPage` 直接导航 `sdk.mihoyo.com` 的 SDK 页即可（公告列表与配图完整渲染）。随之删除 `LocalContentHost` 的反代与 origin 重写（`StartProxy`/`ProxyAsync`/`IsTextual`），只留「纯静态目录 + 回环」一职；全量 393 绿。截图 `screenshots/hyp-login.png`、`screenshots/notices-page.png`。

## 2026-12-08 取证记录（原 `status.md` §3.1–§3.5，2026-12-14 迁入归档）

> 归档理由：这些是**当时的**实测记录，工程结构（head、`EnableUpstreamSpike`、探针）在 P3 之后已不存在，留在 `status.md` 会让读者把历史当成现行状态。现行状态见 `../status.md` §0。

### 3.1 2026-12-08 实测：全量纳入编译已通过

`-p:EnableUpstreamSpike=true`（`src/Starward.LinuxApp/UpstreamSpike.props` 把上游 274 个 `.cs` + 88 个 `.xaml` 链进 Uno head）现在是 **0 错误**。起点是 846 行 / 423 条去重，十七轮下来逐类消掉：Win2D 绘制面（`src/Starward.LinuxApp/Drawing/`，SkiaSharp 实现）、`Starward.Codec`（重写为 Linux 原生绑定）、ComputeSharp/HLSL 向量语义、XAML 侧的 CommunityToolkit 行为与模板控件、以及四处依赖缺陷（P11 `{x:Null}`、P12 字面量转义、P13 `Matrix5x4` 可见性、P18 负数字面量）。

**这只证明编译通过**，不证明能运行：截图/HDR 采样、托盘、小组件宿主三类在运行期由 Linux 侧实现承担，见 `porting-ledger.md` 第 17 轮小节。下一步是把页面真正跑起来（`spike-run`）。

> 2026-12-09：上面的 `EnableUpstreamSpike` 编译入口是**当时的 head 方案**，随 `R3.1` 落地会被删除（上游工程自己成为应用工程）；本节保留为 2026-12-08 的实测记录，不代表当前工程结构，见 `status.md` §3 阻塞表 `B7`。

### 3.2 `Starward.Codec` 已重写为 Linux 版

NuGet 的 `Starward.Codec 0.5.2` 只有 `net10.0-windows7.0`（libavif/libjxl/libultrahdr/lcms2/libvpx 的 P/Invoke 包装），Windows 的 DLL 名字在 Linux 上不存在。做法是取源码重建为 `src/Starward.Linux.Codec/`：同一批反编译源码、soname 改成 `${ORIGIN}` 相对查找，并排除 Media Foundation 解码器；真机 `avifVersion()` 返回 `1.4.2`。本机 `libultrahdr` 缺库，UltraHDR 走能力探测降级。

### 3.3 注册表已接上 prefix（2026-12-08）

上游 11 个文件约 60 处调 `Microsoft.Win32.Registry`。现在用全局 using 别名把 `Registry` 绑到
`src/Starward.Linux/Registry/LinuxRegistry.cs`：游戏键读写 `<data>/prefixes/<folder>/pfx/user.reg`，
其余 HKCU 键读写应用自己的 `<data>/user.reg`，上游调用点一行未改。详情与两个顺带修掉的
`WineRegistryFile` 写入 bug 见 [`porting-ledger.md`](porting-ledger.md) §2.6。

上游 `GameLauncherService`/`GameEntry` 这一环早已打通（探针 seed 一个假安装目录
`<data>/userdata/probe-game/hk4e_cn/config.ini`，`version=5.2.0` 可回读），所以空页面从来不是数据问题；
两处把关的 Skia 侧桩（`DisplayArea`、`Microsoft.Graphics.Display`）已经补完，见 §3.4。

### 3.4 spike-run 已达成：上游 `GameSettingPage` 在真机读写设置（2026-12-08）

`STARWARD_PROBE=upstream-page` 把上游页面导航进 Uno head，现在它按上游自己的代码走完整条链路：

- 页面显示 `1920 × 1080`、全屏勾选、分辨率下拉选中 `1920 × 1080`（截图 `screenshots/upstream-game-setting.png`）；
- HDR 区域出现「当前显示器不支持 HDR」InfoBar —— 这是 Skia 后端如实上报 SDR（P20），不是渲染错误；
- 探针改值后调用页面自己的 `ApplySettingCommand`（`ApplySetting` 是 `[RelayCommand]`，按钮绑的就是它），
  上游 `GameSettingService.SetGameResolutionSetting` 把 `1600 × 900`、全屏关写进
  `<data>/prefixes/hk4e_cn/pfx/user.reg`，文件核对：`Is Fullscreen mode`=0、`Resolution Width`=0x640、
  `Resolution Height`=0x384。

达成它需要补两处 fork（`patches.md` P19/P20）：

| 缺口 | 表现 | 补法 |
|---|---|---|
| `Microsoft.UI.Windowing.DisplayArea` 全桩 | `InitializeResolutionItem()` 抛 `NotImplementedException`（`OnLoaded` 是 `async void`，异常逃逸且无日志）→ 正文空白 | fork 里实现单显示器模型：`Primary` 由窗口像素尺寸推导，`GetFromWindowId` 按窗口中心归属，`CreateWatcher()` 仍抛 |
| `Microsoft.Graphics.Display.DisplayInformation` 全桩 | `CreateForWindowId` 抛 `NotImplementedException`，被上游 `catch` 吞掉 → 分辨率/HDR 全不加载，页面恒 0×0 | fork 里报 SDR：sRGB 原色、白点 80 nit、无 HDR 元数据，`AdvancedColorInfoChanged` 无事件源 |

投放注意：`Uno.WinRT.dll` 的运行时资产在 `~/.nuget/packages/uno.winrt/7.0.65/uno-runtime/net11.0/generic/`，
只改 `lib/net11.0/` 不进 bin；`tools/build-uno-fork.sh --package` 两处都覆盖并保留 `.upstream`。

### 3.5 upstream shell 已顶上来（2026-12-08）

spike 构建里**默认入口已是上游外壳**：`App.OnLaunched` → 上游 `MainWindow` → `MainView`（横幅轮播、游戏切换栏、
miHoYo/HoYoverse 切换、搜索与「…」、教学提示条），`STARWARD_SHELL=port` 才回到移植侧的临时窗。
真机日志：`upstream main: constructed, windowId=1` / `activated, content=Microsoft.UI.Xaml.Controls.Grid` /
`t=0..7 root=Grid actual=819.2000122070312x512`（1024×640 窗口，scale 1.25）；截图 `screenshots/upstream-shell.png`。
上游 `GameEntryService.GetInstalledEntries()` 在探针里读到 seed 的条目（`installed entries=1`、
`hk4e_cn install path=<data>/userdata/probe-game/hk4e_cn`），说明数据链是通的。
缝清单见 [`porting-ledger.md`](porting-ledger.md) §2.8。

**输入注入：可用（2026-12-08 18:00 复测更正）**：早前两版结论（「`xdotool` 换算正确、点击可切页」与「本机 GUI 注入不可用」）
都不作数，两次都是测量方法出错，不是后端缺陷。

| 方式 | 原理 | 实测结果（2026-12-08 18:00） |
|---|---|---|
| `kwin-mcp`（KWin EIS，逻辑坐标） | 合成器侧注入 | ✔ `session_connect(wayland_display="wayland-1", dbus_address="unix:path=/run/user/1000/bus")` → `mouse_click(900,560)`，探针立刻打印 `pointer pressed 541.6,389.6` |
| `dotool`（uinput，内核设备层） | 与合成器无关 | ✔ `printf 'click left\n' | dotool`，同一探针计数 1 → 2 |
| `xdotool`（XTest，X11 协议） | 与窗口同处 Xwayland | ✔ `mousemove 900 500 click 1` → `pointer pressed 541.6,329.6`（前提：`DISPLAY=:0` + `XAUTHORITY=/run/user/1000/xauth_wYfiYb`） |

**「计数为 0」的两个真因（都是取证侧，不是应用侧）**：

0. 应用**不是** Wayland 原生窗口：Uno 7.0.65 只有 X11 宿主（`Uno.UI.Runtime.X11.X11ApplicationHost`），窗口挂在 Xwayland 上
   （`xwininfo` 里是 `0x1600002 "Starward upstream probe" 1024x640+448+213`）。旧结论把它当 Wayland 客户端，才推出「xdotool 永远点不到」。
1. 本会话的 shell 里 `WAYLAND_DISPLAY` / `DISPLAY` / `XAUTHORITY` 曾被清空（`echo` 出来为空），`kwin-mcp session_connect`
   因此直接报 `No Wayland display available`——那是「工具连不上桌面」，不是「注入无效」；显式传 `wayland_display` 与 `dbus_address` 即恢复。
2. 为验证默认构建跑过一次**不带** `-p:EnableUpstreamSpike=true` 的 `dotnet build`，把 `bin` 里的 spike 二进制覆盖成移植侧外壳，
   探针根本没注册事件处理，日志自然 0 条。**探针验证前必须重建 spike**。

复测前置条件：`XDG_RUNTIME_DIR=/run/user/1000`、`WAYLAND_DISPLAY=wayland-1`、`DISPLAY=:0`、
`XAUTHORITY=/run/user/1000/xauth_wYfiYb`；运行时用系统 dotnet（`DOTNET_ROOT=/usr/share/dotnet`）即可，不再需要 aspnetcore 覆盖层（2026-12-08 20:13 复测：`Microsoft.AspNetCore.App 11.0.0` 已装在系统目录）。
坐标换算：`kwin-mcp` 用逻辑坐标（物理 / 1.25），XAML 坐标 = 逻辑坐标 − 客户区原点 `(358,170)`。

**已经收掉的三个问题（2026-12-08）**：

- **两套数据库已合并**：`Starward.LinuxApp/App.xaml.cs` 构造里先 `AppDataLayout.EnsureSeeded()`，再把移植侧 helper 指向上游同一个目录
  （`<data>/Starward/userdata`），两边落在同一个 `StarwardDatabase.db`（实测 `user_version=24`、`GameEntry` 行由上游
  `GameEntryService.SetInstallPath` 写入后可直接读出）。上游另有一个 `GameFile.db`（`Starward.GameInstall.GameFileDatabase`），
  那是上游自己的第二个文件，不是移植侧的分叉。
- 指针输入的两版旧结论（坐标偏移/事件丢失、注入不可用）都已被上面的复测表取代，两个方向的旧说法都不要再引用。
- **启动页壁纸发黑**：`AppBackground.CurrentGameId` 由 `MainView` 的 `x:Bind` 喂入，裸 `Frame` 探针没有任何人赋值，
  `BackgroundImageSource` 恒为 null → 页面坐在黑底上。探针补上同一句赋值后，上游兜底图铺满整页（§2 截图）。
  顺带修掉真实缺陷：上游六处 `@"Assets\..."` 用的是 Windows 分隔符，Linux 上 `File.Exists` 恒 false（见 [`porting-ledger.md`](porting-ledger.md) §2.8）。
- **启动按钮只剩齿轮**：根因不在状态机也不在转换器，而是**上游 `App.xaml` 的资源图从未进入 head 的
  `Application`**——`x:Bind` 生成的代码用 `ResourceResolverSingleton.ResolveResourceStatic("BoolToVisibilityReversedConverter", …)`
  取转换器，取不到时 `Converter` 为 null，布尔 `false` 被直接赋给 `Visibility`，隐式 bool→Visibility 把面板收成 `Collapsed`。
  当时的修法是 `MergeUpstreamResources()`（把资源图的扁平键并进 head），按钮文字随即恢复；**2026-12-12 这条缝已拆除**——
  head 的 `App` 改为继承上游 `Starward.App`、删除 `src/Starward.LinuxApp/App.xaml`，资源图由上游 App.xaml 提供（`F61`）。
  细节见 [`porting-ledger.md`](porting-ledger.md) §2.8「第四个依赖约束」。
  同时探针给 seed 的安装目录补了一个空的 `YuanShen.exe`，让 `IsGameExeExistsAsync` 走“已安装”分支。
