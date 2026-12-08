# 当前状态

> **唯一职责**：回答“现在是什么状态、什么能用、卡在哪、下一步做什么”。
> **不负责**：需求口径（见 `requirements.md`）、覆盖率（见 `porting-ledger.md`）、功能可用性（见 `acceptance-table.md`）、历史（见 `archive/`）。
> 更新时机：每次实质推进、每次阻塞或解阻之后。只写“现在”，历史进 `archive/changelog.md`。

最后更新：2026-12-08。

---

## 1. 分支与构建

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno` |
| 解决方案 | `Starward.slnx` |
| Uno | `Uno.Sdk 7.0.22`（`global.json`）/ 运行时包 `Uno.WinUI 7.0.65` |
| 外壳 TFM | `net11.0-desktop`，`UnoFeatures=Skia;Toolkit;WebView;MediaPlayerElement` |
| 应用层状态 | 上游 `src/Starward/**` **0 文件纳入编译**；`Starward.LinuxApp` 现有 8 个手写页面是临时验证壳（见台账例外表） |

## 2. 已经能跑的东西

| 能力 | 证据 |
|---|---|
| 上游外壳 `MainWindow`/`MainView` 真机渲染（spike 构建默认入口） | 日志 `upstream main: constructed, windowId=1`、`t=7 root=Grid actual=819.2x512`；横幅轮播 + 游戏切换栏 + miHoYo/HoYoverse 切换可见，`screenshots/upstream-shell.png`；已知输入缺陷见 §3.5 |
| 上游 `GameSettingPage` 在 Uno head 里渲染并读写设置 | `STARWARD_PROBE=upstream-page`：日志 `navigate returned True`，页面回填 `1920 × 1080` 全屏，`ApplySettingCommand` 写回 `1600 × 900` 窗口化并由 `GameSettingService` 回读一致；截图 `screenshots/upstream-game-setting.png` |
| 上游 `GameLauncherPage` 的「开始游戏」经 dwproton 拉起真实客户端 | `STARWARD_PROBE_INVOKE=1` 走 `ClickStartGameButtonCommand` → `GameLaunchService`（`src/Starward.Linux/Games/GameLaunch.cs`）→ 进程链 `wineserver → winedevice.exe → YuanShen.exe`，原神 7.2.0 弹用户协议（`screenshots/upstream-launcher-genshin-7.2.0.png`）；Linux 上这一步原本被 `UseShellExecute + Verb="runas"` 变成 `xdg-open`（见 `porting-ledger.md` §2.9） |
| 上游 `GameLauncherPage` 在 Uno head 里渲染 | `STARWARD_PROBE=upstream-page STARWARD_PROBE_PAGE=launcher`：日志 `navigate returned True` / `Loaded event fired`，分区下拉、右上设置、右下计时圈与「开始游戏」按钮均在上游 XAML 里；壁纸由上游 `AppBackground` 兜底图 `UI_CutScene_1130320101A.png` 铺满（截图 `screenshots/upstream-game-launcher.png`） |
| 上游 `GameSettingService` 读写前缀注册表 | `STARWARD_PROBE=upstream-registry`：读 `1920x1080 fullscreen=True`、写 `2560x1440 fullscreen=False` 并回读一致（`registry seam ok`） |
| dwproton 真实拉起原神并通过反作弊 | 进程链 `proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643；`screenshots/m1-genshin-agreement.png` |
| 运行时端到端单测（`STARWARD_E2E=1`） | `ProtonLaunchIntegrationTests`，首建 prefix 328 MB，冷启动 4–8 s |
| 安装栈（上游 `Starward.GameInstall` 原样引用） | 真机跑通下载阶段：`2974 chunk files, network 146,431,312,377 bytes`，35 s 落盘 331 MB |
| 托盘（StatusNotifierItem + DBusMenu 右键菜单） | `busctl --user` 可见 `org.kde.StatusNotifierItem-<pid>-1`，菜单 8 行，Event 能唤出窗口/退出 |
| WebView 渲染（Skia + X11 provider） | **2026-12-08 重测（自建件事故之后）**：本地页（中文 + 定时 JS）与远程页（`starward-static.scighost.com` 过场动画页）都正常渲染，用包内官方原件与自建件结果一致；NVIDIA 上需关 DMABUF 渲染器（已自动处理） |
| WebView 消息面（`chrome.webview` 桥） | 页面注入 `window.chrome.webview`，双向 JSON 通 |
| 注册表读写（`user.reg`） | 读入再序列化**字节级一致**；写后用 `wine reg query` 回验一致 |
| 手柄按键映射 | `Silk.NET.SDL` 枚举到真实 device；evdev 事件解码有真机用例 |

## 3. 卡住的地方

| # | 阻塞 | 影响 | 现状 |
|---|---|---|---|
| B1 | **WebKitGTK 无法在“不改 URL”的前提下替换响应** | 米哈游登录页只能本地供给，origin 变成回环 → 跨源调 API 失败（`Network Error`）；公告页这类整站反代不受影响 | 已定性为平台能力缺口；上游 issue 草稿在 [`issues/webkitgtk-resource-replacement.md`](issues/webkitgtk-resource-replacement.md)，待提交。登录类功能全部冻结 |
| B2 | 登录/战绩/抽卡刷新需要真账号 | 8 类功能只能验到“请求链路通、错误映射对” | 冻结，等用户提供账号或明确替代路径 |
| B3 | Skia 绘制替换只完成编译面 | Win2D 面已由 `src/Starward.LinuxApp/Drawing/` 兼容层顶上（编译 0 错误），但运行期行为只验过设置页这一条链路；截图/HDR/小组件绘制仍需逐个真机验 | 排在运行期验收里逐目录过 |
| B4 | 上游应用层已全部纳入编译，但只有 `GameSetting` 一个目录真机跑通（读 + 写，§3.4） | 其余 22 个目录按路线 A 口径**都还不算移植完成** | 编译 0 错误（§3.1）；按 §4 顺序逐目录推进 |
| B5 | `hyg_cn`（官服星布谷地）从未在 dwproton 下拉起过 | 四款验收底线之一，未验证即无法结案 | 本机有 `~/Games/hyg_cn` 1.0.0（官方形状 `config.ini`），上游 `GameId.hyg_cn = ERYDdvf0w8`、数据库表映射齐全，只差真机跑一次 |

## 3.1 2026-12-08 实测：全量纳入编译已通过

`-p:EnableUpstreamSpike=true`（`src/Starward.LinuxApp/UpstreamSpike.props` 把上游 274 个 `.cs` + 88 个 `.xaml` 链进 Uno head）现在是 **0 错误**。起点是 846 行 / 423 条去重，十七轮下来逐类消掉：Win2D 绘制面（`src/Starward.LinuxApp/Drawing/`，SkiaSharp 实现）、`Starward.Codec`（重写为 Linux 原生绑定）、ComputeSharp/HLSL 向量语义、XAML 侧的 CommunityToolkit 行为与模板控件、以及四处依赖缺陷（P11 `{x:Null}`、P12 字面量转义、P13 `Matrix5x4` 可见性、P18 负数字面量）。

**这只证明编译通过**，不证明能运行：截图/HDR 采样、托盘、小组件宿主三类在运行期由 Linux 侧实现承担，见 `porting-ledger.md` 第 17 轮小节。下一步是把页面真正跑起来（`spike-run`）。

## 3.2 `Starward.Codec` 已重写为 Linux 版

NuGet 的 `Starward.Codec 0.5.2` 只有 `net10.0-windows7.0`（libavif/libjxl/libultrahdr/lcms2/libvpx 的 P/Invoke 包装），Windows 的 DLL 名字在 Linux 上不存在。做法是取源码重建为 `src/Starward.Linux.Codec/`：同一批反编译源码、soname 改成 `${ORIGIN}` 相对查找，并排除 Media Foundation 解码器；真机 `avifVersion()` 返回 `1.4.2`。本机 `libultrahdr` 缺库，UltraHDR 走能力探测降级。

## 3.3 注册表已接上 prefix（2026-12-08）

上游 11 个文件约 60 处调 `Microsoft.Win32.Registry`。现在用全局 using 别名把 `Registry` 绑到
`src/Starward.Linux/Registry/LinuxRegistry.cs`：游戏键读写 `<data>/prefixes/<folder>/pfx/user.reg`，
其余 HKCU 键读写应用自己的 `<data>/user.reg`，上游调用点一行未改。详情与两个顺带修掉的
`WineRegistryFile` 写入 bug 见 [`porting-ledger.md`](porting-ledger.md) §2.6。

上游 `GameLauncherService`/`GameEntry` 这一环早已打通（探针 seed 一个假安装目录
`<data>/userdata/probe-game/hk4e_cn/config.ini`，`version=5.2.0` 可回读），所以空页面从来不是数据问题；
两处把关的 Skia 侧桩（`DisplayArea`、`Microsoft.Graphics.Display`）已经补完，见 §3.4。

## 3.4 spike-run 已达成：上游 `GameSettingPage` 在真机读写设置（2026-12-08）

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

## 3.5 upstream shell 已顶上来（2026-12-08）

spike 构建里**默认入口已是上游外壳**：`App.OnLaunched` → 上游 `MainWindow` → `MainView`（横幅轮播、游戏切换栏、
miHoYo/HoYoverse 切换、搜索与「…」、教学提示条），`STARWARD_SHELL=port` 才回到移植侧的临时窗。
真机日志：`upstream main: constructed, windowId=1` / `activated, content=Microsoft.UI.Xaml.Controls.Grid` /
`t=0..7 root=Grid actual=819.2000122070312x512`（1024×640 窗口，scale 1.25）；截图 `screenshots/upstream-shell.png`。
上游 `GameEntryService.GetInstalledEntries()` 在探针里读到 seed 的条目（`installed entries=1`、
`hk4e_cn install path=<data>/userdata/probe-game/hk4e_cn`），说明数据链是通的。
缝清单见 [`porting-ledger.md`](porting-ledger.md) §2.8。

**输入注入：待复测（2026-12-08 09:35 修订）**：早前记的「`xdotool` 坐标按逻辑像素解释、乘 1.25 落物理像素，
换算正确、点击 `原神` 卡片能切页」这条**当天晚些时候无法复现**，已降级为「历史测量，需复测」。

复测记录（本轮，逐项实测）：

| 后端 | 注入方式 | 结果 |
|---|---|---|
| Wayland（继承 `WAYLAND_DISPLAY=wayland-1`） | `kwin-mcp mouse_click`（EIS，逻辑坐标） | 窗口 `active`，点击 `原神` 卡片与中部区域，`upstream main: pointer pressed` 计数 **0** |
| Wayland | `xdotool mousemove 403 637 click 1` | 指针落到物理 (503,796) 且在窗口内，计数 **0** |
| X11（`env -u WAYLAND_DISPLAY`） | `xdotool mousemove 583 375 click 1`，`getactivewindow` 确认是本窗口 | `pointer moved` / `pointer pressed` 均 **0** |
| X11 | `kwin-mcp keyboard_key Tab` | `upstream main: key down` **0** |

同一个二进制下「探针页」与「上游外壳」都收不到事件，说明不是某一棵可视树的命中测试问题。
`mouse_drag` 后 `window_geometry` 仍是 `(358,142,819x540)`，排除「拖拽区盖住整窗」。
结论：**本机上 GUI 注入当前不可用**，验收一律走探针（`STARWARD_INVOKE` 等程序化触发），
不把「点击发生过」当证据；此条与早前测量冲突，下一轮要用可复现的脚本重测后再定稿。

**已经收掉的三个问题（2026-12-08）**：

- **两套数据库已合并**：`Starward.LinuxApp/App.xaml.cs` 构造里先 `AppDataLayout.EnsureSeeded()`，再把移植侧 helper 指向上游同一个目录
  （`<data>/Starward/userdata`），两边落在同一个 `StarwardDatabase.db`（实测 `user_version=24`、`GameEntry` 行由上游
  `GameEntryService.SetInstallPath` 写入后可直接读出）。上游另有一个 `GameFile.db`（`Starward.GameInstall.GameFileDatabase`），
  那是上游自己的第二个文件，不是移植侧的分叉。
- 指针输入的旧结论（坐标偏移、事件丢失）已被上面的复测表取代，不要再引用「换算正确、点击可用」的说法。
- **启动页壁纸发黑**：`AppBackground.CurrentGameId` 由 `MainView` 的 `x:Bind` 喂入，裸 `Frame` 探针没有任何人赋值，
  `BackgroundImageSource` 恒为 null → 页面坐在黑底上。探针补上同一句赋值后，上游兜底图铺满整页（§2 截图）。
  顺带修掉真实缺陷：上游六处 `@"Assets\..."` 用的是 Windows 分隔符，Linux 上 `File.Exists` 恒 false（见 [`porting-ledger.md`](porting-ledger.md) §2.8）。
- **启动按钮只剩齿轮**：根因不在状态机也不在转换器，而是**上游 `App.xaml` 的资源图从未进入 head 的
  `Application`**——`x:Bind` 生成的代码用 `ResourceResolverSingleton.ResolveResourceStatic("BoolToVisibilityReversedConverter", …)`
  取转换器，取不到时 `Converter` 为 null，布尔 `false` 被直接赋给 `Visibility`，隐式 bool→Visibility 把面板收成 `Collapsed`。
  `Starward.LinuxApp/App.xaml.cs` 的 `MergeUpstreamResources()` 把上游资源图的扁平键并进 head 后，按钮文字恢复
  （日志 `upstream resources merged: … converter=BoolToVisibilityReversedConverter`）。细节见 [`porting-ledger.md`](porting-ledger.md) §2.8「第四个依赖约束」。
  同时探针给 seed 的安装目录补了一个空的 `YuanShen.exe`，让 `IsGameExeExistsAsync` 走“已安装”分支。

## 4. 下一步（按顺序）

1. 数据库已合并（§3.5），移植侧 `Pages/*` 退役时把 `Starward.Linux.Data.StarwardDatabase` 一并删掉，只留上游 `DatabaseService`。
2. `GameInstall` 目录：选址对话框已按真实 API 跑通（版本/资源/空间/默认路径全对，见 [`porting-ledger.md`](porting-ledger.md) §1 表与 §2.8「第六个缝」）；
   还差真实下载/暂停/续传/修复——那是长任务，要单独排。
3. 每推进一个目录，同步更新 `porting-ledger.md` 的状态列；运行期缺什么按 `patches.md` 口径补依赖或登记平台缺失。
4. 登录类维持冻结（R8.1/R8.5），不写替代实现，也不在推进序列里。
5. 功能页数据面的边界已量清（[`porting-ledger.md`](porting-ledger.md) §2.10.2）：17 页首屏全部停在**应有的空状态**，设置面九个子页读到真实值（§2.10.1）。
   剩下的数据缺口只来自登录态与游戏数据，不再是界面缺陷。

## 5. 现行实测事实索引

编号沿用历史 F 编号，避免文档互相引用时错位；**只列对当前决策还有约束力的条目**。

| # | 事实 |
|---|---|
| F20 | Uno 7.0.65 的 X11 WebView 子窗口尺寸已随布局同步（旧“固定 200×150”结论来自 7.0.22 + Xvfb） |
| F21 | NVIDIA 上 WebView 白屏真因是 WebKit 的 DMABUF 渲染器；`WEBKIT_DISABLE_DMABUF_RENDERER=1` 后正常 |
| F26 | 托管 `Environment.SetEnvironmentVariable` 对该变量无效，**必须 libc `setenv` 且在 WebKit 初始化前**；已不需要自重启 |
| F22 | `WebResourceRequested` 在 Uno X11 里已实现（P1）：请求改写为回环 `http://<host>.localhost:<port>/`，`nativeImplementation` 管理本地文件供给 |
| F17/F23–F25 | dwproton 拉起原神过反作弊；`proton run` 异步且退出码恒 0，只能按 `/proc` 观测；`WINEPREFIX` 带尾斜杠需 `TrimEnd('/')`；首个进程是 `wineboot.exe` |
| F13/F14 | 真实 `config.ini` 有 `uapc={...}`、`downloading_mode=`（空值）等键；`SetGameConfigIniAsync` 会丢空值键并重排 → 切服只做定点替换 |
| F34/F35 | 上游三处 `Kernel32.CreateHardLink` 被 NTFS/ReFS 判断挡住，btrfs 上不崩、退化为整份复制（失去硬链接复用） |
| F5/F6 | `user.reg` 98 节 / 148,955 字节，读入再序列化字节级一致 |
| F36 | 画面设置：原神三个 DWORD 键、星铁/绝区零共用宽高键 + 全屏键语义不同（1 全屏 / 3 窗口），星铁帧率要同时把画质预设置 0 |
| F30 | 抽卡链接可从 `<install>/<Game>_Data/webCaches/*/Cache/Cache_Data/data_2` 读出，不依赖 WebView |
| F37 | 上游 `Grpc.AspNetCore` 需要 `Microsoft.AspNetCore.App` 共享框架；本机只有 `Microsoft.NETCore.App`，探针用 `/tmp/dotnet11` 叠加速运行时（`DOTNET_ROOT` 指向它，且 muxer 必须是复制件而非软链），发布侧需声明该依赖或自包含发布 |
| F38 | wine 的 `user.reg` 写回必须走「解析 → 改内存 → 原子重写」，`dword:` 值重写前要真解析（惰性字段不触发解析会写成 0）；键名比较只用解析后的反转义结果，别二次反转义 |
| F39 | Skia 后端上 `DisplayArea` 与 `Microsoft.Graphics.Display.DisplayInformation` 都是生成桩：前者抛异常打断 `OnLoaded`，后者被上游 `try/catch` 吞掉 → 页面静默停在初始值。两处都已在 fork 里实现（P19/P20），语义是「单显示器 + SDR」 |
| F40 | `ComboBox`/`NumberBox` 只有在页面自己赋值后才显示设置值；页面加载链一断，界面就停在控件默认值，**不要**据此判断绑定坏了 |
| F49 | Uno 的 `CoreWebView2.Profile` 是**能力接口转发**（`ISupportsWebViewProfile`）：X11 provider 不实现它时，上游 `CutsceneResourceWindow` 的 `Profile.PreferredColorScheme = …` 抛 `NotImplementedException`、被 `catch` 后 `Close()`，窗口一闪就关（`_logger` 在 Linux 无输出，只能靠 `Console.Error` 才能看到）。fork 已补（P29），窗口可常驻 |
| F50 | X11 provider 的 `WebResourceRequested` **只改写顶层导航**（`TryRewriteForInterception` 由 `ProcessNavigation` 调），页面 JS 发出的 `fetch("https://starward.local/…")` 不会进回环服务器 → 依赖该请求做宿主握手的页面（如过场动画页）永远显示「无法连接 Starward」。要做子资源拦截得走 `webkit_web_context_register_uri_scheme` 或 `send-request` 信号 |
| F46 | 会话锁屏在 Linux 上由 login1 的 `Lock`/`Unlock` 信号取代 `WTSRegisterSessionNotification`：`SessionLockMonitor` 订阅后用上游同一条 `MainWindowStateChangedMessage{SessionLock=true}` 通知（`porting-ledger.md` §2.11，真机以 `gdbus emit` 注入验证） |
| F42 | 设置页九个子页在不登录的情况下全部读到真实值（版本、数据文件夹、截图目录、语言、下载限速、UIGF 版本），路径统一落在 `<data>/Starward/userdata` 之下；`AdvancedSetting` 显示「已是安装版」是上游非便携分支的固定文案，不是缺陷（证据 `porting-ledger.md` §2.10.1） |
| F47 | 「本地构建的 `Uno.UI.WebView.X11.dll` 会让 WebView 整片白屏」**不成立（2026-12-08 撤回）**：同一台机器上 Debug 与 Release 两种自建件都能渲染本地页面（色数 240、与官方原件同）与远程页面，当日的白屏发生在登录 SPA 上、无法复现为构建问题。`tools/build-uno-fork.sh` 仍不默认重建这个程序集，但需要改它时必须 Release 构建并登记投放（P29） |
| F44 | WebKitGTK 的视图画在独立的 X11 子窗口（`"Uno WebView <n>"`，`Override Redirect: yes`）里：`import -window <子窗口 id>` 才能取到画面，应用跑 Wayland 原生后端时没有依附点、内容不可见 |
| F45 | 2026-12-08 曾按「回环同源代理」方向对登录页做过一轮取证（代理、桥诊断、点击试验），经用户裁定后**全部回滚**：代理代码、登录页 Linux 缝、探针分支、§3.6 与 `porting-ledger` §2.12 均已删除；登录类功能继续按 R8.1/R8.5 冻结 |
| F48 | 第三方「Uno 资产」是编自 Uno 6 的预编译 XAML，Uno 7 的类型改名/降可见性都会在**运行期**才炸（`FrameworkElement.BackgroundProperty` 不存在、`FrameworkTemplateBuilder` 移命名空间、模板工厂构造函数由公开变 internal）。定位靠 `ilpatch --find-type`，修法靠 `--retarget-call` / `--retarget-type` + fork 放开可见性（P22–P24） |
| F27/F28 | Tmds `MessageWriter` 是带偏移的 ref struct，传参即丢正文；`av` 节点必须先写 variant 签名 |
