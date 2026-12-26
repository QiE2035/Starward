# 当前状态

> **唯一职责**：回答“现在是什么状态、什么能用、卡在哪、下一步做什么”。
> **不负责**：需求口径（见 [`requirements.md`](requirements.md)）、覆盖率（见 [`porting-ledger.md`](porting-ledger.md)）、功能可用性（见 [`acceptance-table.md`](acceptance-table.md)）、历史（见 `archive/`）。
> 更新时机：每次实质推进、每次阻塞或解阻之后。只写“现在”，历史进 `archive/changelog.md`。

最后更新：2026-12-26。

---

## 0. 进行中（开工前先看这一节）

> 交接约定：进行中的工作必须有仓库痕迹——代码在分支上、状态写在这里。**不要用 `git stash` 承载未完成工作**（它不出现在 `git log` / `git status` / 任何文档里，一次压缩之后就等于不存在）。

| 项 | 值 |
|---|---|
| 当前任务 | **视频背景偶发整窗闪烁已修复（2026-12-26，F119，提交 `f0bb245`；Uno fork `eb9b7a7b`）**；旧「界面交互重构」已完成（F118）；旧「Linux 移植待办：缺口收尾与真机回归」验收清账暂停（用户要求先做 UI、暂不测具体功能） |
| 分支 / HEAD | `feat/linux-uno`（远端 `my-fork`，HEAD `f0bb245`）；Uno fork `linux-fixes` 顶部 `eb9b7a7b`；CommunityToolkit fork `linux-fixes` 顶部 `ca03b890`（tooling `03dd4494`）；均以 `forks.lock.json` 为唯一事实来源 |
| 时间线 | `tree-53fe69dc6038e9c5`「修复视频背景偶发窗口闪烁」已完成；`tree-a06755c5ad5fe642`「运行环境与启动配置交互重构」已完成（运行环境页、游戏设置拆页、游戏页工具 chip、文档与测试收尾）；`tree-a6164c9df2ceca1e`「Linux 移植待办：缺口收尾与真机回归」暂停（F99–F118 已完成，验收清账余 8 个 🟡 与 N1，待用户确认后恢复）；`tree-30ee84e569c61c46`、`tree-0697f643a86a0203` 已完成 |
| 上一项 | 视频背景偶发整窗闪烁修复（2026-12-26，F119，提交 `f0bb245`，Uno fork `eb9b7a7b`）；再上一项界面交互重构收尾（2026-12-23，F118，文档 `85e5c69`，代码 `835bf04`/`d1184d8`/`421f10d`）；再上一项 B12 过场动画资源窗口关闭崩溃修复（2026-12-22，F117，提交 `d83d5eb`） |
| 未收口 | 本次 UI 重构按用户指示只检查界面，未做功能与真实下载/安装测试（`13045`）；旧验收表仍余 8 个 🟡（Codec、Gacha、GameInstall、GameLauncher、GameRecord、GameSetting、GamepadControl、Passport）与 N1（GitHub 匿名 API 限流下未端到端验证真实 runner/组件下载、HUD/PROTON_LOG 未实际启动游戏、protonfixes 全局开关与每游戏 HUD 未实现）；视频闪烁修复只在隔离数据 + 本机 NVIDIA/XWayland 上验证，未在其它 GPU/驱动/Wayland 直接后端复测，也未在 AUR 二进制包上重打包验证 |
| 下一步 | 等待用户查看视频背景闪烁修复结果与总体反馈；经用户确认后恢复旧时间线，清账剩余 8 个 🟡（Codec、Gacha、GameInstall、GameLauncher、GameRecord、GameSetting、GamepadControl、Passport）与 N1 |

### 复现与取证配方（新会话直接照抄）

| 项 | 值 |
|---|---|
| 构建 | 首次：`tools/forks.sh sync`（按 `forks.lock.json` 从 GitHub Release 取 12 个 fork 包到 `artifacts/forks-feed`）；然后 `dotnet build Starward.slnx`（包缓存隔离在仓库 `.nuget/packages`，不碰 `~/.nuget`）。fork 改动本地验证：`tools/forks.sh build-local` |
| 运行 | `env DISPLAY=:0 XAUTHORITY=/run/user/1000/xauth_<id> XDG_DATA_HOME=<数据目录> setsid ./src/Starward/bin/Debug/net11.0-desktop/Starward > /tmp/out.log 2>&1 < /dev/null &`（`<id>` 用 `ls /run/user/1000/xauth_*` 查当前文件） |
| 数据目录 | 从 `~/.local/share/Starward` 复制一份到 `/tmp/sw-x` 再用（`/tmp` 重启即失，按需重建）；不要拿真实游戏目录做破坏性测试，先备份并明确恢复 |
| 杀进程 | **`pkill -x Starward`**；不要用 `pkill -f`（会匹配到这条 shell 自己） |
| 截图与点击 | 本机是 Wayland + XWayland（缩放 1.25）。截图用 `spectacle -b -n -f -o /tmp/x.png`；`import` 可能报缺文件名；`kwin-mcp screenshot(region)` 对本应用子窗口可能返回纯黑。真实鼠标输入用 `kwin-mcp`（KWin EIS，逻辑坐标，先 `window_geometry` 读窗口 frame/client）或 `ydotool`（uinput）；`xdotool` 在本机不可靠，不要用 |
| fork | `~/projects/github/uno`、`~/projects/github/Windows`（子模块 `tooling`）；均为 `linux-fixes` 分支；commit 以 `forks.lock.json` 为准 |
| 日志 | `<data>/Starward/logs/starward.log`（`Starward.Linux.Logger`，`INF/WRN`）与 `<data>/Starward/log/Starward_<yyMMdd>.log`（上游 Serilog；file sink 可能为空，见 F52） |

---

## 1. 分支与构建

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno`（2026-12-22 更新） |
| 解决方案 | `Starward.slnx` |
| Uno | `Uno.Sdk 7.0.22`（`global.json`）/ 运行时包 `Uno.WinUI 7.0.65`；`.NET SDK 11.0.100`（`rollForward=latestFeature`） |
| 依赖消费 | 根 `nuget.config`（`globalPackagesFolder=.nuget/packages`、`packageSourceMapping`）+ `forks.lock.json` + `tools/forks.sh`；fork 包源 `artifacts/forks-feed` |
| 应用工程 | `src/Starward/Starward.csproj`，`Sdk=Uno.Sdk`、单目标 `net11.0-desktop`、`UnoFeatures=Skia;Toolkit;WebView;MediaPlayerElement`；入口是上游 `src/Starward/Program.cs` |
| 应用层状态 | 上游工程**就是**应用：`src/Starward/**`（2026-12-21 实测 275 `.cs` + 89 `.xaml`）编译进唯一可执行文件；`Starward.Linux` 是平台层；`Starward.Compat` 提供缺失控件兼容；`Starward.Setup.Core` 保留（上游 `Features/Update` 需要 `ReleaseClient` 等类型）；head、`Setup`、`Launcher`、`XamlProbe`、`publish.cs` 已删（P3，2026-12-13） |
| 测试 | `dotnet test Starward.slnx --no-build`：435 通过 / 0 失败（2026-12-23 实测；含 RuntimeEnvironmentServiceTests、ComponentManagerTests、RunnerInstallerTests、FallbackRunnerTests、GameWrapperTests、ExtraProgramConfigurationTests、GamePrefixNameTests、GameLaunchTests、RunningGameProcessTests、UrlSchemeArgumentsTests 等；并行偶发 `RunningGameProcessTests.Paused_process_still_counts_as_running` 等，单跑与复跑通过） |

## 2. 已验证的关键能力

逐项功能可用性与证据以 [`acceptance-table.md`](acceptance-table.md) 为准；这里只列当前最关键的事实。

| 能力 | 状态与证据 |
|---|---|
| 上游外壳与核心页面 | `MainWindow` / `MainView` / `GameSelector` / `GameLauncher` / `GameSetting` / 过场动画资源管理都跑在上游代码上；窗口 1500×845，截图 `screenshots/p3-upstream-app.png`、`screenshots/p4-game-setting-tabs.png`、`screenshots/cutscene-window-close.png` |
| 游戏启动（dwproton） | `GameLaunchService` → `ProtonSession` → `proton waitforexitandrun`；已实测进程链 `proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643（F17/F23）；2026-12-22 隔离数据首启原神前缀 `hk4e_cn`、未初始化前缀时跳过 HDR 写入（F105） |
| 安装与预下载 | 上游 `Starward.GameInstall` 真机跑通下载阶段（2974 个 chunk，35 s 落盘 331 MB）；预下载走 RPC 子进程经 Unix socket，用户已确认 9.78 GB 预下载全程跑完（F97）；2026-12-22 隔离数据跑完完整安装/暂停恢复/修复/更新/卸载（F110：hyg_cn 完整安装 14 GB，hk4e 7.2.0→7.3.0 更新）；更新时目标文件已是 7.3.0，真实补丁下载/应用未触发 |
| 托盘与多窗口 | StatusNotifierItem + DBusMenu 菜单可用（F90）；窗口隐藏/恢复到托盘可逆（F91） |
| WebView | 本地页与远程页可渲染；`chrome.webview` 消息面双向可用；页面 `fetch` 与 `XMLHttpRequest` 经脚本消息桥交给 `WebResourceRequested`（P3，F22/F50）；过场动画页真机加载 310/310 条资源（F103）；HYP 登录窗口可打开并渲染登录页（F107） |
| 注册表 | `user.reg` 读入再序列化字节级一致；游戏键与 HKCU 键分流（F5/F6、F38、F85/F86） |
| 视频壁纸与 Skia 绘制 | mpv render API + 外部 GL 纹理，硬解、原尺寸原帧率（F93/F96/F98）；自定义背景校验走 Skia（F71/F72） |
| 编解码 | 原版 `Starward.Codec` 纯托管壳 + 系统 `libjxl`/`libavif`/`libultrahdr`/`liblcms2` + resolver；JXL/AVIF 2048×1152 真图解码通过（F57） |
| 截图 | `org.freedesktop.portal.Screenshot` 链路已验证（F27） |

## 3. 卡住的地方 / 未完成项

| # | 阻塞或缺口 | 影响 | 现状 |
|---|---|---|---|
| B1 | **WebKitGTK 无法在“不改 URL”的前提下替换响应** | 米哈游登录页只能本地供给，origin 变成回环 → 同源 API / Cookie 错位；公告页这类整站反代不受影响 | 平台能力缺口；issue 草稿在 [`issues/webkitgtk-resource-replacement.md`](issues/webkitgtk-resource-replacement.md)，待提交。登录类功能按 `R8.1`/`R8.5` 冻结 |
| B2 | 登录/战绩/抽卡刷新等需要真账号 | 只能验到请求链路与错误映射，不能端到端验数据 | 冻结，等用户提供账号或明确替代路径 |
| B3 | 全量验收缺口未清账 | `acceptance-table.md` 的 8 个 🟡 项（3、5、7、8、10、11、12、14）与 N1；真实补丁下载/应用、图形/HDR、手柄回放、登录数据等仍缺 | 按 `R16.6` 推进；不在已完成路径上阻塞 |
| B5 | ~~`hyg_cn`（官服星布谷地）尚未在 dwproton 下拉起过~~（2026-12-22 已解） | 四款验收底线之一缺启动证据 | F112/F113 隔离数据经 dwproton 启动 `hyg_cn`：前缀 `hyg_cn` 创建、`PetitPlanet.exe` 进程出现，调试 shell 可打开；真实 `~/.local/share/Starward` 数据未改 |
| B8 | **`App.Exit` 之后进程在原生卸载阶段 abort**（`vkDestroyDevice`，NVIDIA 620.85.02） | 退出码 134；崩溃转储里看不到「正常退出」 | 已定性归档 F84，属 Uno X11/Vulkan 卸载路径或驱动，未修 |
| B9 | ~~`Windows.System.Launcher.LaunchFolderAsync` 在 Uno 7.0.65 仍是 `NotImplemented` 桩~~（2026-12-22 已解） | 上游 14 处「打开文件夹」入口不再抛 `NotImplementedException` | 已在 Uno fork `b8883d31` 实现两重载（`xdg-open`），F108；真机测试调用返回 true |
| B11 | ~~AUR `PKGBUILD` 的 `source` 指向不存在的 `v0.1.0` 源归档，`makepkg` 未通过~~（2026-12-22 本地已解） | 三种 PKGBUILD 已在仓库内准备并本地 `makepkg` 通过：`starward`（固定 `4379d4d` 源码归档）、`starward-git`（`feat/linux-uno` 分支）、`starward-bin`（预编译归档）；均含 `mpv`（`libmpv.so.2`） | `starward-bin` 的 `source` 指向尚未发布的 GitHub Release `v0.1.0` 资产；发布时需上传本地 `artifacts/packaging/starward-0.1.0-linux-x86_64.tar.zst`（244M，已忽略，sha256 `a390abd7…`），否则干净环境无法下载。当前不发布 AUR |
| B12 | ~~过场动画资源窗口在设置对话框仍打开时关闭（标题栏 X 或 Alt+F4），主进程崩溃：`System.AccessViolationException` 于 `Uno.UI.Runtime.X11.X11Accessibility.BuildTree`~~（2026-12-22 已解） | 关闭资源窗口后整个应用退出；2026-12-22 两次复现（Alt+F4 与标题栏 X） | 已在 Uno fork `63eee8d7`（P40）修复：`X11XamlRootHost.Close` 在渲染线程收尾后同步 `DisposeAccessibility()`，排队回调新增 `_host.Closed.IsCompleted` 防护；F117 连续 3 次关闭验证存活 |

## 4. 下一步（按顺序）

1. 按 `R16.6` 清理验收表剩余 8 个 🟡 与 N1；GitHub API 限额恢复后补验 N1 的真实 runner/组件下载（当前按钮错误已正确显示 `API rate limit exceeded`），补 HUD/PROTON_LOG 实际启动与每游戏 HUD。

已冻结、不进序列：登录类（`R8.1`/`R8.5`）、应用内自更新（`R4.10`）、Windows 目标（`R4.11`）。

## 5. 现行实测事实索引

编号沿用历史，避免文档互相引用时错位；**只列仍约束当前决策或被现行文档引用的条目**，未列条目已归档或不再适用。

| # | 事实 |
|---|---|
| F5/F6 | `user.reg` 98 节 / 148,955 字节，读入再序列化字节级一致 |
| F17/F23–F25 | dwproton 拉起原神并通过反作弊（`proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643，冷启动 4–8 s）；`proton run` 异步且退出码恒 0，只能按 `/proc` 观测；`WINEPREFIX` 带尾斜杠需 `TrimEnd('/')`；新前缀首个进程是 `wineboot.exe` |
| F21/F26 | NVIDIA 上 WebView 白屏真因是 WebKit DMABUF 渲染器；`WEBKIT_DISABLE_DMABUF_RENDERER=1` 有效，必须用 libc `setenv` 且在 WebKit 初始化前设置 |
| F22/F50 | X11 WebView：顶层导航改写为回环 `http://<host>.localhost:<port>/`；页面 `fetch` / XHR 走 document-start shim → `unoWebView` 脚本消息桥 → 同一 `WebResourceRequested` 处理器并回写 `Response`（Uno `6ac7a695` + XHR 桥 `9042168a`，P3）。WebKitGTK 以混合内容拦截 https→http 回环，不能靠 loopback 实现页面 fetch；过场动画页真机 310/310（F103），HYP 登录页 XHR 真机 200/1574 字节（F107） |
| F27/F28 | Tmds `MessageWriter` 是带偏移的 ref struct，传参即丢正文；`av` 节点必须先写 variant 签名。功能 17 的截图 portal 证据在 `acceptance-table.md`，不要误引为 F27 |
| F34/F35 | 上游三处 `Kernel32.CreateHardLink` 被 NTFS/ReFS 判断挡住，btrfs 上不崩、退化为整份复制（失去硬链接复用） |
| F38 | wine 的 `user.reg` 写回必须走「解析 → 改内存 → 原子重写」，`dword:` 值重写前要真解析（惰性字段不触发解析会写成 0）；键名比较只用解析后的反转义结果 |
| F48 | 第三方「Uno 资产」是编自 Uno 6 的预编译 XAML；2026-12-20 起由 CommunityToolkit fork 按 Uno 7.0.65 重建 8.2.251219 包，Uno fork 同时保留 P23/P24；不再用 IL 改包 |
| F49 | Uno 的 `CoreWebView2.Profile` 是能力接口转发；X11 provider 未实现时上游 `CutsceneResourceWindow` 设置 `PreferredColorScheme` 抛 `NotImplementedException` 并被 `catch` 后关闭窗口。fork 已补 P29（存值，不驱动 WebKitGTK 配色） |
| F52 | 上游 Serilog 的 file sink 在真机上目录已创建但文件可能为空（sink 静默失败）；排查请用 stderr/Console 或 `Starward.Linux.Logger` 日志 |
| F57 | `Starward.Codec 0.5.2` 是纯托管壳；原版 dll 放在 `third_party/Starward.Codec/0.5.2/`，系统库 + `DllImportResolver` + `tools/codec-shims.sh` 提供 `jxl_threads` 显式加载；原 `src/Starward.Linux.Codec/` 已删 |
| F58 | `Starward.HPatch 0.1.1` 是纯托管 hdiff 补丁引擎，被 `Starward.GameInstall` 的分块/整包更新使用，必须保留 |
| F59 | `Matrix5x4Factory`/`EffectColorMatrix` 已于 2026-12-12 迁入 `src/Starward.Linux/Drawing/`；上游 `Features/Codec/HDR10GammaEffect.cs`、`Features/Screenshot/ImageViewWindow2.xaml.cs` 直接用平台层类型 |
| F60 | Uno 7.0.65 的 Win2D 源码有 Skia 实现，但类型全是 `internal`（只导出 `Matrix5x4`）；`src/Starward.Linux/Drawing/` 约 40 个 `Canvas*`/`Effect*` 类型是应用侧必需的平台实现，不是重复实现 |
| F61 | 不要构造第二个 `Application` 实例取资源：构造函数会重置 `Application.Current`，随后 `new Window()` 找不到 `X11XamlRootHost`。应用直接继承上游 `Starward.App` |
| F65 | `Uno.Sdk` 默认关闭版本特性生成；`src/Starward/Starward.csproj` 显式打开 `GenerateAssemblyVersionAttribute` 与 `GenerateAssemblyInformationalVersionAttribute`，否则 `AppVersion` 为空、UA 非法并导致 XAML 加载挂住 |
| F64 | CommunityToolkit 8.2.251219（Uno 6 资产）与 Uno 7.0.65 的兼容问题由 fork 重建包 + Uno fork P31（`FrameworkElement.BackgroundProperty`）解决；8.3.261208 仍与 Uno 7.0.65 不兼容，保持 8.2.251219 |
| F67 | `GameLauncherSettingDialog` 的翻页依赖 Uno 默认 `FlipView` 面板；不要覆盖 `ItemsPanel`，否则右侧只换高亮不换页 |
| F71/F72 | 自定义背景校验改用 `PixelSampler.TryReadBgra`（Skia）；`SKBitmap.Decode(data)` 按原文件解码，不能传 0×0 目标尺寸（`SKBitmap.Decode` 会恒返回 null） |
| F80/F81 | 退出必须恢复上游 `App.Current.Exit()` 语义（已删 `AppLifecycle.RequestExit`）；锁屏监视订阅 login1 `Lock`/`Unlock` 并跨线程投递 `SessionLock=true/false`，不能只发 Locked |
| F82 | `WindowBase.Minimize` 用 `OverlappedPresenter.Minimize`；`SetIcon` 死代码已删；`IsMaximizable/IsResizable=false` 照上游恢复；`_MOTIF_WM_HINTS` 与最小化状态在真机验证过 |
| F84 | 进程退出后仍在原生卸载阶段 abort（`vkDestroyDevice`，NVIDIA 620.85.02）；见 B8 |
| F85/F86 | 游戏注册表键须映射到对应 prefix 的 `user.reg`；前缀未由 Proton 初始化时写入要拒绝，不能凭空造半成品 prefix |
| F90/F91 | 托盘 SNI/DBusMenu 已接进 `App.EnsureSystemTray()`；窗口隐藏/恢复用 `X11WindowVisibility`（`XUnmapWindow`/`XMapWindow`），`WindowHandle` 通过 `X11WindowId` 反射取真实 X11 id |
| F92 | Uno `SplitView` 的 `LightDismissLayer` 曾留在内容区吞掉全部鼠标事件；fork `b4d013e5`（P32）修复 |
| F93/F96/F98 | 视频壁纸走 mpv render API + 外部 GL 纹理（硬解、原尺寸原帧率）；GL 状态污染导致花屏已由 `MpvGlState` 修复；单核约 30% 属 Uno 合成固有成本，不降分辨率/帧率 |
| F94 | 从游戏页返回后选择页卡片行整排空白：`CloseGameInfoGrid()` 补 `SelectedIndex = -1` 后同会话恢复；冷启动直接进选择页时，`MainView` 在 `LauncherConfigs` 尚未填充前调用 `ShowGameInfosIfNoGames()`，设 `SelectedIndex=0` 不触发 `SelectionChanged`，卡片行空白。修复：`LoadContentAsync()` 完成后再调用一次 `ShowGameInfosIfNoGames()`，并在列表为空时直接返回。2026-12-22 隔离数据清空 `CurrentGameId` 后冷启动直接进选择页：卡片行正常显示（截图 `screenshots/f94-cold-start.png`）。**已修复** |
| F97 | 预下载 RPC 走 `$XDG_RUNTIME_DIR/starward/rpc-<SessionId>-<版本>.sock`（UDS），`Program.Main` 支持 `rpc` 子命令；用户已确认真机跑完 9.78 GB 预下载 |
| F99 | 游戏选择页图标间距：Uno `ListViewItemPresenter` 忽略 `ContentMargin`；fork `c073cf03`（P36）转发到 `Padding`。2026-12-22 隔离数据真机：游戏选择页图标行与列表行间距正常、图标与文字不重叠。**已复验** |
| F100 | 视频壁纸下窗口偶发透明：mpv 渲染后 GL 状态未还原，`MpvGlState.TryCapture/Restore` 成对包裹。2026-12-22 隔离数据真机：mpv 加载视频背景后多次切换游戏页与选择页，窗口背景正常渲染、无透明。**已复验** |
| F101 | 切换游戏或切换页面后「运行中」状态回退、计时器丢失：Linux 游戏进程在 Proton/Wine 下可能位于新的 Unix session，`RunningGameProcess.Find` 按当前 session 过滤会漏掉游戏进程；`CheckGameRunningAsync` 先被 `CheckGameVersion` 置为 `StartGame`，找不到进程便停留「开始游戏」。修复：`Find` 去掉 sessionId 与 `IsStopped` 过滤（`IsProcessPending` 仍保留暂停判定），`CheckGameRunningAsync` 记录异常日志；单测 7 通过（含跨 session 与暂停进程）；2026-12-22 隔离数据真机：原神运行中切到设置页再返回游戏页，以及切到绝区零页再切回原神页，按钮均保持运行中、计时继续，日志出现 `Game is running ("YuanShen.exe", <pid>)`。**已复验** |
| F102 | 依赖引入收口：Uno fork `QiE2035/uno@38200e97`（`linux-fixes-7.0.65`）、CommunityToolkit fork `QiE2035/Windows@ca03b890`（`linux-fixes-8.2.251219`）、tooling `03dd4494`；`forks.lock.json` + `tools/forks.sh` + 仓库内 `.nuget/packages`；旧 facade/shim/IL 改包工具已删；2026-12-22 XHR 桥升至 Uno `9042168a`（F107），LaunchFolderAsync 升至 `b8883d31`（F108），X11 开窗清理升至 `63eee8d7`（F117），视频背景闪烁修复升至 `eb9b7a7b`（F119） |
| F103 | 过场动画资源管理：X11 标题 UTF-8（P37，9454abee）、WebView 原生子窗口置顶（P38，b8103148）、页面 fetch 消息桥（P3，6ac7a695）、反斜杠路径修正、删除崩溃修复（P39，38200e97；JSValue finalizer 二次释放）。真机 310/310、删除 51 个 `.usm` 后 259/310，已从备份恢复。2026-12-22 更新/恢复真机回归：删去 manifest 内 `Video_Reunion_73.usm`（41,645,248 B），隔离数据打开 Genshin 设置→资源管理，勾选「星之归还」后底部显示待下载 64.5 MB（2 项），确认应用后页面显示「更改已完成」、58/310、9.21 GB；恢复文件 SHA-256 与备份一致（`721046cc…`）。热更新判定：把 `Persistent/base_res_version_hash` 改为全 0 后重启，主按钮显示「热更新」；恢复后重启回到「开始游戏」。未执行真实热更新下载 |
| F104 | 过场动画资源管理窗口关闭入口：移除 `ExtendsContentIntoTitleBar=true`，恢复窗口管理器标题栏；标题栏关闭按钮与 Alt+F4 均能关闭窗口（截图 `screenshots/cutscene-window-close.png`）。2026-12-22 复测发现：当 Genshin 设置对话框仍打开时关闭资源窗口，主进程在 `X11Accessibility.BuildTree` 报 `AccessViolationException` 退出（两次复现，B12）；B12 已于 2026-12-22 由 F117（Uno fork `63eee8d7`，P40）修复 |
| F105 | 首次启动原神（prefix 尚未由 Proton 初始化）时，`GameLauncherService.SetGenshinEnableHDR` 捕获 `WinePrefixNotInitializedException`，记录 `Wine prefix is not initialized; skipping HDR setting before launch: "<prefix>"` 后继续启动；Proton 随之创建 `prefixes/hk4e_cn/pfx`（system.reg、drive_c 完整）并拉起原神窗口（2026-12-22 隔离数据实测）。新前缀目录名由 `GamePrefixName.For(GameBiz)` 决定（如 `hk4e_cn`、`nap_cn`、`hyg_cn`），不再使用商店 ID；旧目录不迁移。 |
| F106 | URL Scheme 生产注册：`LinuxEntryPoint.Run` 启动时调用 `LinuxStartup.RegisterUrlSchemes()`（portable 模式跳过），写 `~/.local/share/applications/com.starward.linux.desktop` 与 `~/.config/mimeapps.list`，并调用 `update-desktop-database` 刷新 `mimeinfo.cache`；AUR `starward.desktop` 补 `x-scheme-handler/starward` 与 `starward-hyp-login` 的 `MimeType`。2026-12-22 隔离 XDG 实测：两个 scheme 在 mimeapps/mimeinfo 均指向该 desktop，`xdg-mime query default starward` 与 `gio mime x-scheme-handler/starward` 返回 `com.starward.linux.desktop`。端到端激活：在隔离数据启动主实例（PID 322024）后，第二实例携带 `starward-hyp-login://thirdLogin?...` 在 1.0 s 内以 0 退出，主实例日志写入 `Handling starward-hyp-login URL`；带 URL 冷启动同样记录该日志。`AppInstance_Activated` 改用跨平台 `UrlSchemeArguments.TryGetUrl`，`starward://` 调 `UrlProtocolService.HandleUrlProtocolAsync`，`starward-hyp-login://` 仍走 `HypThirdPartyLoginMessage`。`dotnet build` 0 errors，测试 392/392。HYP 登录窗口初始化问题已修（F107）；真实登录回调未验。 |
| F107 | HYP 登录窗口与 XHR 桥：`HypLoginWindow.xaml(.cs)` 去掉 `User32.SetWindowLong`（Linux 抛 DllNotFound）、移除 `OverlappedPresenter` 限制（窗口卡 1×740）、`CenterInScreen(520, 740)` 移入 `InitializeWindow`、WebView 初始不再 `Collapsed`（Uno 不触发 `DOMContentLoaded`，页面停在 spinner）；Uno P3 桥在 `9042168a` 补 `XMLHttpRequest`（方法/请求头/body→`__uno_resource_request`，响应按 text/json/arraybuffer/blob/document 回填，同步回退原生）。2026-12-22 隔离 XDG 真机窗口 520×740 渲染出短信/密码登录页，注入测试 XHR `GET https://hyp-api.mihoyo.com/index.html` 返回 200/1574 字节；`forks.lock.json` 升至 `9042168a`。真实登录/回调未验 |
| F108 | P8：Uno fork `b8883d31` 在 `Launcher.skia.cs` 实现 `LaunchFolderAsync` 两重载（通过 `xdg-open` 打开 `StorageFolder.Path`，不存在/启动失败返回 false；`FolderLauncherOptions.ItemsToSelect` 无 xdg-open 等价，按所在文件夹打开）；14 处上游调用共享该入口。2026-12-22 临时探针调用两重载均返回 true（`LaunchFolderProbeTests`，已删除）；`dotnet build` 0 errors；Uno 包发布到 `linux-fixes-7.0.65`，lock 同步至 `b8883d31` |
| F109 | 2026-12-22 三种本地 PKGBUILD：`packaging/aur/starward`（`pkgrel=3`，固定 commit `4379d4d` 源码归档，12 个 fork 包哈希与 `forks.lock.json` 同步）、`starward-git`（`pkgver()` 供分支）、`starward-bin`（`source` 指向 `v0.1.0` 预编译归档，sha256 `a390abd7…`）；共用 `../starward.desktop` 与 `../starward-launcher.sh`。三个包本地 `makepkg` 均通过（219M / 218M / 219M，文件清单一致、依赖含 `mpv`）；未发布 AUR，`.SRCINFO` 仍不入库。`packaging/aur/README.md` 记录发布时需复制共享文件、上传 bin 资产 |
| F110 | 安装/修复/更新/卸载回归（2026-12-22，隔离 `HOME`/XDG 数据，完成后已清理）：`hyg_cn` 从「安装游戏」开始完整安装 2258 个 chunk（网络 12.84 GB、落盘 14.00 GB，30 MB/s 左右），暂停后目录停止增长、继续恢复，HTTP/2 EOF 重试后成功；`config.ini` 写入 `channel=1`、`game_version=1.0.0`，DB `InstallPath` 指向隔离目录。删除 manifest 内 `.../blocks/00/00000050.blk` 后点「修复游戏」，日志 `1 of 2258 files need repair`，7.8 s 完成且 SHA-256 恢复。`hk4e_cn` 用 reflink 副本把 `game_version` 改为 7.2.0（`channel=1`），重启后按钮显示「更新游戏」；更新日志 `Start patching 1262 files, network: 6673394827 bytes`、`Delete 28 outdated files`、`Start verifying 2800 chunk files`、`0 of 2800 files need repair`，结束写回 `game_version=7.3.0`、`channel=1`，按钮回「开始游戏」。卸载确认后删除 2260 个文件，DB `InstallPath` 置空，按钮回「安装游戏」。**遗留缺口**：更新时副本目标文件已是 7.3.0，1262 个 patch 项没有实际下载/应用 hdiff；`hk4e_cn` 完整安装未重新跑 |
| F111 | 运行环境页（2026-12-22）：`Runtime/RuntimeEnvironmentService.cs` 汇总 `RuntimeCatalog`/prefix 元数据并提供默认运行时、维护与诊断命令；`Runtime/MangoHudProbe.cs` 探测宿主 MangoHud 层；`Features/Setting/RuntimeEnvironmentPage.xaml(.cs)` 接入 `MainView` 左侧导航（设置上方）。默认运行时持久化到 `Settings.DefaultRuntimeId`，MangoHud / Proton 日志开关写入 `Settings.EnableMangoHud` / `Settings.EnableProtonLog`；启动路径按默认运行时解析 runner（显式值失效回退自动），把 `MANGOHUD` 与 `PROTON_LOG`/`PROTON_LOG_DIR` 传入 `ProtonSession`，并在启动后写 prefix 元数据记录 runner/版本。页面支持刷新、设为默认、复制诊断命令、prefix 重建/清理（二次确认，拒绝运行中/路径穿越）。测试 402/402 通过；2026-12-22 隔离数据真机：页面正常渲染（截图 `screenshots/runtime-environment-page.png`），两个开关与默认运行时均写入数据库并刷新徽标，复制命令可从剪贴板读出，重建只删 pfx 与 `starward-prefix.json` 并保留 `logs/proton.log`，清理删除整个前缀目录。**未验**：用 MangoHud/PROTON_LOG 实际启动游戏；组件源与组件管理已由 F115 补齐 |
| F112 | 附加程序/包装层（2026-12-22）：`Games/GameWrapper.cs` 提供每游戏包装层配置（无/gamescope/gamemoderun/自定义 argv 前缀，`game-wrappers.json`）与 `WrapperCommandBuilder`；`Games/ExtraProgram.cs` 扩展 GameBiz、工作目录、继承游戏 env，`ExtraProgramStore` 按游戏读写；新增 `Games/ExtraProgramLauncher.cs`（精确可执行路径白名单 + 同 prefix 环境）、`Games/CommandLine.cs`；`GameLaunchService` 将 Proton 命令包入包装层，观测到游戏进程后派生 `AfterGameStart` 程序，并提供手动同环境启动。初版 `GameLauncherSettingDialog` 新增「Linux 选项」页（F118 已拆为「兼容启动」「附加程序」两页）：包装层下拉、额外参数/自定义命令、附加程序列表（启用、时机、手动启动、删除）与添加表单。`Lang` 增加 22 个键；`RuntimeExecutablePolicy` 支持精确路径白名单。测试 416/416（当前全量 435/435）；2026-12-22 隔离数据真机（`/tmp/sw-extra-ui-2035`，完成后清理）：手动添加程序并点「手动启动」出现成功提示；`game-wrappers.json` 落盘；自定义包装脚本收到 `proton waitforexitandrun /home/qie2035/Games/hyg_cn/PetitPlanet.exe` 后成功拉起游戏（前缀 `hyg_cn` 创建、`PetitPlanet.exe` 进程出现），`AfterGameStart` 附加程序在游戏进程出现约 10 s 后派生（日志 `Started extra program '测试程序' ... after game start.`）。**测试注意**：隔离路径需含数字，dwproton protonfixes 会对 `STEAM_COMPAT_DATA_PATH` 取最后一串数字；`/tmp/sw-extra-ui` 无数字会触发 `IndexError`，属路径问题。gamescope/gamemoderun 真实启动由 F116 补验 |
| F113 | 调试 shell（2026-12-22）：`GameLauncherPage` 初版在 `StartGame/GameIsRunning/UpdateGame/UpdatePlugin` 状态显示右侧栏按钮，未运行点击给「游戏未运行」提示（F118 起改为仅 `GameIsRunning` 显示 chip）；`OpenDebugShellAsync` 调 `GameLaunchService.StartDebugShell`，经 `DebugShell.Resolve`（补全 `ResolvedPath`）和 `BuildArguments`，以同一 runner/env/prefix、cwd 为游戏目录拉起终端。根因修复：GNU env 不接受 `NAME=VALUE` 之后的 `-u`（报 `env: "-u": 没有那个文件或目录`，shell 退出导致 Konsole 立即关窗），`BuildArguments` 改为先全部 `-u NAME` 再赋值。测试 416/416；2026-12-22 隔离数据真机启动 `hyg_cn` 后点击按钮，Konsole（PID 26420）与 bash 持续运行，`/proc/<bash>/cwd=/home/qie2035/Games/hyg_cn`，environ 含隔离 `STEAM_COMPAT_CLIENT_INSTALL_PATH`/`STEAM_COMPAT_DATA_PATH`/`STEAM_COMPAT_INSTALL_PATH` 且无 `MANGOHUD`/`UMU_ID`/`WINEPREFIX`，截图 `screenshots/debug-shell.png`。**未验**：其它终端模拟器仅按 argv 构造单测 |
| F114 | 运行期区服切换（2026-12-22）：`Games/RuntimeChannelSwitch.cs` 只对 `hk4e/hkrpg/nap` 的国服/B 服客户端开放，调用 `GameConfigIni.SetChannel` 定点改写 `channel`（1/14）、自动备份，同 prefix 有进程时拒绝，官服 → B 服且缺 `sdk_version` 时返回 SDK 提示（不阻断）；`GameLauncherPage` 右侧栏新增带「官服/B 服」字样的按钮（F118 起为卡片 chip），`ContentDialog` 显示当前值、当前→目标下拉、说明、SDK 提示与错误，运行中/安装更新中先提示退出，成功后 toast 并刷新标签。`Lang` 增加 13 个键。测试 422/422。2026-12-22 隔离数据真机（临时副本 `hk4e_cn`，真实游戏目录未改，完成后清理）：`channel=14 → 1` 成功并生成 `config.ini.starward-20261222141057.bak`，标签变「官服」并弹成功提示；删除 `sdk_version` 后目标 B 服显示黄色「安装 B 服客户端」提示；用 `STEAM_COMPAT_DATA_PATH=<prefix>/hk4e_cn` 的 `sleep` 伪造运行进程，确认时错误文本显示「该游戏正在运行（34085 (sleep)），请先退出游戏再切换区服。」且配置未改；进程结束后 `channel=1 → 14` 成功并生成第二个备份，标签回「B 服」。截图 `screenshots/runtime-channel-switch.png`。**未验**：`hkrpg`/`nap` 未逐游戏真机切换；运行中拦截未用真实游戏进程验证 |
| F115 | M4 环境管理（2026-12-22）：`ProtonRuntime` 统一表示 Proton/Wine/Umu/Custom（`RunnerKind`，`IsManaged` 标记托管运行时）；`FallbackRunnerLocator` 探测系统 `wine`/`umu-run` 与 `CustomRunnerStore`（`<data>/runtimes/custom-runners.json`）；`RuntimeLocator` 以 Proton 优先并供 `GameLaunchService` 解析默认运行时；`ProtonSession` 为 Wine/Umu 使用 `WINEPREFIX`/`STARWARD_WINE_PREFIX` 并移除 `STEAM_COMPAT_*`，为 Umu 设置 `GAMEID=starward`/可选 `PROTONPATH`，Custom 参数置于 exe 前；`ComponentManager` + `RunnerInstaller` + `ReleaseDownloader` + `ArchiveExtractor` 支持 Proton/DXVK/VKD3D 的 GitHub Release 下载、解压安装到 `<data>/runtimes`/`<data>/components`、版本选择与删除，fallback 启动前把 x64/x32 DLL 注入 prefix 并设置 `WINEDLLOVERRIDES`；`RuntimeEnvironmentService`/`RuntimeEnvironmentPage` 增加组件源、安装、版本列表、启用/删除、自定义 runner 增删与托管运行时删除。测试 433/433；`dotnet build Starward.slnx` 0 错误。2026-12-22 隔离数据真机（`/tmp/sw-m4-2035`，完成后清理）：页面显示运行时列表新增 `umu-run`；添加自定义 runner `tester` 并删除（`custom-runners.json` 写回 `[]`）；将默认运行时设为 `umu-run` 后组件区显示 Proton/DXVK/VKD3D 来源与安装按钮，来源保存写入 `Settings.RunnerSource.Proton`；放置本地假 DXVK 3.0 后刷新显示版本行，「设为使用」写入 `Settings.ComponentVersion.Dxvk=3.0`；截图 `screenshots/runtime-environment-m4.png`。**未验**：点击「安装 Proton」时 GitHub 匿名 API 返回 `API rate limit exceeded for 104.28.166.48`（界面正确显示错误），真实下载/解压/安装未端到端；protonfixes 全局开关与每游戏 HUD 仍未实现 |
| F116 | 验收清账与包装层补验（2026-12-22）：N2 的 `gamescope`/`gamemoderun` 真机验证（隔离 `/tmp/sw-n2-2035`，完成后清理）：gamescope 进程 `gamescope -- dwproton/proton waitforexitandrun .../PetitPlanet.exe` 出现「星布谷地」嵌套窗口并显示协议页；gamemoderun 启动后游戏进程环境含 `LD_PRELOAD=libgamemodeauto.so.0`/`WINE_LD_PRELOAD=libgamemodeauto.so.0`；同 prefix 残留进程时正确抛 `PrefixBusyException`。验收表行 1 Background、行 9 GameSelector、行 19 Setting 改 ✅（行 9：2026-12-22 隔离真机「查找已安装游戏」快速查找无记录提示、选择 `/home/qie2035/Games` 后列出 `nap_cn`/`hyg_cn`/`hk4e_cn` 版本与体积，关闭未添加；`LauncherConfigView.xaml.cs` 新增 `HasUsableInstallPath` 过滤空白/相对/根目录 `InstallPath`，避免全盘扫描。行 19：九个分区均为上游 XAML、上游无 JSON 配置导入/导出入口，原缺口删除）。验收表现存 18 ✅ / 8 🟡；全量测试 433/433（并行偶发 `RunningGameProcessTests.Paused_process_still_counts_as_running` 单跑通过） |
| F117 | B12 资源窗口关闭崩溃（2026-12-22）：Uno fork `QiE2035/uno@63eee8d7`（P40）在 `X11XamlRootHost.Close` 的渲染线程 Join 之后、`_closed.SetResult()` 之前同步调用 `DisposeAccessibility()`，并在 `X11Accessibility.QueueTreeBuild` 的回调中增加 `_host.Closed.IsCompleted` 守卫；重新打包并发布 6 个 Uno nupkg（`linux-fixes-7.0.65`），`forks.lock.json`、AUR PKGBUILD 哈希同步，Starward 重新构建 0 errors、全量测试 433/433。隔离数据真机（`/tmp/sw-b12-2035`，AT-SPI IsEnabled=true，完成后清理）：设置对话框保持打开时连续 3 次关闭资源窗口（两次 Alt+F4、一次标题栏 X），主进程均存活，每次都释放该窗口的 AT-SPI 连接，日志无 `BuildTree`/AccessViolation/未处理异常，截图 `screenshots/cutscene-close-fixed.png`。稳定包 `_commit` 指向 `d83d5eb`、`pkgrel=4`，`starward-git` `pkgrel=2` |
| F118 | 界面交互重构（2026-12-23，按用户 13045「先做好UI，具体功能不用测」）：`RuntimeEnvironmentPage` 重构为摘要卡（当前方案+诊断入口）、安装进度卡（可取消）、运行时卡片（使用中/推荐/不可用徽章，`⋯` 菜单复制命令/移除）、组件常驻区（DXVK/VKD3D 当前使用、安装、版本设为使用/停用/移除）、启动选项、前缀卡片（游戏名/ID/状态/明细/目录、`⋯` 重建/删除，运行中禁用）、高级折叠（来源地址/诊断/打开日志目录）；新增 58 个 `RuntimeEnvironmentPage_*` 语言键，来源/自定义 runner/添加自定义 runner 改为对话框；构建 0 errors（提交 `835bf04`）。`GameLauncherSettingDialog` 由单一「Linux 选项」拆为「兼容启动」（包装层下拉+条件字段）与「附加程序」（空状态、列表行、添加卡片与文件/文件夹选择器）两页，新增 `CompatibilityHint`、`ExtraProgramTiming`、`ExtraProgramEnabled` 3 键（提交 `d1184d8`）。`GameLauncherPage` 右侧栏改为卡片风格 chip：区服 chip（图标+官服/B 服文字），调试 shell chip（图标+文字，仅 `GameIsRunning` 显示）（提交 `421f10d`）。三次隔离界面检查通过（运行环境页滚动逐区检查、添加 runner 对话框、游戏设置两页与游戏页 chip）；`dotnet build Starward.slnx` 0 错误，全量测试 435/435 通过（并行偶发 3 项单跑/复跑通过）。按用户要求未做安装/下载等功能测试；旧验收清账未变 |
| F119 | 视频背景播放偶发整窗闪烁修复（2026-12-26）：现象=视频壁纸播放时约每 20–60 s 出现 10–20 ms 整窗全零（透明），X11 父窗与 GL 子窗同时采样确认（`xprobe3` 连续采样父窗与 GL 子窗；pbuffer 对照 180 s 出现 2 次）。根因=Uno fork `X11OpenGLGraphicsContext.MakeCurrentExternal()` 在 UI 线程（`SKCanvasVisual.Paint` 取「当前上下文」时）把共享 GLX context 临时绑到 pbuffer drawable；NVIDIA 620.85.02 GLX + XWayland 下随后某次 `glXSwapBuffers` 偶发呈现空 back buffer。排除=retained FBO 读回非零/Blit 后默认 FB 读回全零（排除内容丢失与 Blit）、GL 无错误、强制全量重绘仍现、direct 模式（不绑 retained FBO）仍现、独立 GLX 压力测试无全零、X11 Expose 不清窗。修复=Uno fork `eb9b7a7b`（P34 修订）：`MakeCurrent()` 改绑窗口 drawable（`MakeCurrentRaw()`）并删除 pbuffer 路径；窗口默认 FBO 对该 context 完整（`0x8CD5`），mpv 渲染上下文正常创建。Starward 侧只更新 `forks.lock.json` 与两个 AUR PKGBUILD 哈希（提交 `f0bb245`）。验证（本机实测）：同诊断构建 `UNO_X11_NOPBUFFER=1` 240 s 0 次全零；最终官方构建（无诊断代码）300 s `xprobe3` 采样 2,955,519 次 0 次全零、`mpv: render context ready` 且视频帧在刷新（两帧截图差分 54.3）；`dotnet build Starward.slnx` 0 错误、`dotnet test` 435/435。未验：其它 GPU/驱动/Wayland 直接后端与 AUR 二进制包 |

## 6. 文档维护

- 入口：[`README.md`](README.md)；需求口径：[`requirements.md`](requirements.md)；覆盖率：[`porting-ledger.md`](porting-ledger.md)；可用性：[`acceptance-table.md`](acceptance-table.md)。
- 文档与代码冲突时以代码行为为准，并在同一轮修正文档（`requirements.md` R14.3）。
- 过时内容移入 `archive/`，现行文档不引用归档条目；归档文件顶部有历史快照声明。
