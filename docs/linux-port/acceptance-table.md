# 功能面验收表

> **唯一职责**：回答“这个功能在 Linux 上是否可用、靠什么可用、缺什么”。
> **不负责**：移植完成度（见 [`porting-ledger.md`](porting-ledger.md)）、需求口径（见 [`requirements.md`](requirements.md)）、进度（见 [`status.md`](status.md)）。
> 更新时机：功能行为、替代手段或缺口变化时。

验收对象：`src/Starward/Features/` 下 **23 个功能目录 + 4 个基类文件**（口径见 `requirements.md` R2.4/R5）。

> 当前应用工程就是 `src/Starward`（Uno/Skia），head 已于 2026-12-13 删除；本表判定标准是“**真机上上游代码的行为**是否可用”。Linux 新增界面与接线另见文末一节，不计入 27 行汇总。

## 状态口径

| 标记 | 含义 |
|---|---|
| ✅ | 该功能在 Linux 上可用，且**有证据**：单测编号、提交、截图或真机记录 |
| 🟡 | 主路径可用，但有明确列出的缺口；缺口未填不算完成 |
| ⛔ | 尚未开始，或卡在某个前置（写明卡在谁身上） |
| 🚫 | 平台确实不提供（写明替代手段；不冒充等价） |

**判定原则**：一行的 ✅ 必须能指到证据。没有证据的"应该能用"一律写 🟡 并在缺口里点名。

## 基类（4 项）

| # | 文件 | 状态 | 落地位置 | 说明 |
|---|---|---|---|---|
| B1 | `PageBase.cs` | ✅ | `src/Starward/Features/PageBase.cs`（上游文件本身，P3 前 head 里另有一份同名实现，已删除） | `OnNavigatedTo` 走 `PageNavigation.Resolve`，提供 `CurrentGameId/CurrentGameBiz/HasGame/UnloadCancellationToken`；`LauncherPage` 已继承 |
| B2 | `WindowBase.cs` | ✅ | `src/Starward/Features/WindowBase.cs`（上游文件本身） | 无 HWND/DWM：`Show/Hide/CenterInScreen` 用 `AppWindow` + `DisplayArea`，`UIScale` 取 `XamlRoot.RasterizationScale` |
| B3 | `ContentDialogBase.cs` | ✅ | `src/Starward/Features/ContentDialogBase.cs`（上游文件本身） | 默认主按钮；无窗口级 owner 依赖 |
| B4 | `GameFeatureConfig.cs` | ✅ | `src/Starward/Features/GameFeatureConfig.cs`（上游文件）+ `src/Starward.Linux/Games/GameFeatureCatalog.cs`（Uno 侧镜像表） | 平台目录按 `GameBiz` 分派，页面用 `GamePage` 枚举；`GameFeatureCatalogTests` 锁定与上游矩阵一致 |

## 功能（23 项）

| # | 功能 | 状态 | 已落地 / 证据 | 缺口 |
|---|---|---|---|---|
| 1 | Background | ✅ | **由上游 `AppBackground`/`BackgroundService` 执行**：图片壁纸（`BitmapImage.SetSourceAsync` + `PixelSampler` 取强调色）、视频壁纸（mpv render API → 外部 GL 纹理 → Skia 画布，硬解、原尺寸原帧率；F96 花屏已于 2026-12-15 修复）、自定义背景导入（Skia 校验 + 复制到 `<UserData>/bg`）。截图 `screenshots/p4-game-launcher.png`、`screenshots/mpv-video-background-zzz.png` | 备注：视频跳过/暂停只在窗口最小化时生效；`F71`/`F72`（自定义背景校验与 Skia 解码）已于 2026-12-13 修掉 |
| 2 | CloudGame | ✅ | `Games/CloudGameService.cs`（三条官方云游戏页 URL、`/proc` 进程探测）+ 启动器「云游戏」按钮（portal 开网页），7 例单测，截图 `screenshots/cloud-game.png` | 真机（2026-12-07）触发按钮回调：`org.freedesktop.portal.OpenURI` 返回成功并记日志 `opened the cloud game page https://ys.mihoyo.com/cloud/#/download`，默认浏览器是 `microsoft-edge.desktop`；云游戏客户端在 Linux 不存在，`/proc` 探测恒 false 属平台事实（只开网页版） |
| 3 | Codec | 🟡 | `Imaging/Thumbnailer.cs`、`ImageEffects.cs`（模糊/裁剪/压暗）、`WidgetCardRenderer` 共用；**游戏图标改为从启动器 API 拉取并缓存**：`Games/GameIconService.cs`（`GetAsync(GameInfo)`、md5 旁车判新旧、临时文件+Move 原子写、失败只 WARN 不抛；`GameIconServiceTests`(7) 含 `STARWARD_LIVE=1` 真机用例，实测 5 个游戏各下到 96×96 PNG），启动器详情区显示真实图标（截图 `screenshots/launcher-icon.png`） | 上游 56 处 Win2D effect 链未逐条重画；`GenshinHDRLuminanceSettingDialog` 加载 `Scene.jxr`/`UI.jxr`，JXR 依赖（jxrlib）未接入，构建期转 PNG 尚未完成 |
| 4 | Database | ✅ | `Data/StarwardDatabase.cs`（PRAGMA 迁移、Dapper 类型映射、KVT、备份）；与上游同表结构 | — |
| 5 | Gacha | 🟡 | **由上游 `Features/Gacha/` 执行**（`GachaPage.xaml` 的导入/导出/账号列表/统计与趋势按钮、`UigfImporter`、`UigfExporter`、`GachaStatistics`、`GachaUrlReader`、`GachaFetchService`、`GachaTrendRenderer`）；真机截图 `screenshots/p4-gacha-log.png`（抽卡记录页在 Linux 上渲染正常） | 抽卡链接从游戏内浏览器缓存读取（`<Data>/webCaches/*/Cache/Cache_Data/data_2`）不依赖 WebView；**尚未用新 authkey 端到端取到记录**（缓存里的链接过期，需要先在游戏内重开记录页）；统计/五星分布/趋势图的数据层有单测，界面未逐项截图 |
| 6 | GameAccount | ✅ | `Accounts/GameAccountRepository.cs`、`GameAccountService.cs`；真机 1,543,004 字节 `user.reg` 捕获→切换→恢复字节一致；3 例转义键名单测 | — |
| 7 | GameInstall | 🟡 | **直接托管上游安装栈**：`GameInstall/GameInstallHost.cs` 用 DI 装 `AddStarwardGameInstall()`（`Starward.GameInstall` 在 Linux 上 0 错编译，csproj 注释本就要求跨平台可构建），`GameInstall/InstallService.cs` 提供 `InitializeAsync/StartAsync/PrepareAsync/Pause/Stop/Find/All` + `InstallSnapshot.Describe()`；启动器页「安装到 + 安装/更新 + 暂停 + 停止 + 进度行」；`GameInstall/GameInstallPlanner.cs` 本地 `config.ini` × 服务端包信息出计划（`GameInstallPlannerTests` 13，含 `STARWARD_LIVE=1`）；**真机跑通下载阶段**：`[PrepareStep]` → `[GameChannelSdkStep] SDK resource is null, skip.` → `[ChunkInstallStep] Start downloading 2974 chunk files, network: 146431312377 bytes`，35 s 落盘 331 MB、进度行显示 `Downloading · 0.2% · 235.1 MiB/136.37 GiB`（截图 `screenshots/install-page.png`，日志 `docs/linux-port/logs/install-2026-12-07.log`）；**2026-12-22 隔离数据完整回归（F110）**：hyg_cn 从「安装游戏」完整安装 2258 个 chunk/14 GB（暂停/继续、EOF 重试成功），删除 manifest 内 1 个 chunk 后修复（1/2258、SHA-256 恢复），hk4e 7.2.0→7.3.0 更新（按钮显示「更新游戏」；1262 patch 项、删 28 个旧文件、2800 文件校验 0 缺、config 写 7.3.0），卸载 2260 个文件（DB `InstallPath` 置空、按钮回「安装游戏」）；`GameInstall/InstallServiceTests` 2 例（`STARWARD_LIVE=1` 门控）、`UninstallTests` 3 例（含截图备份与目录不存在）；启动器页「卸载」带确认框，隔离数据真机验证删除 `/tmp/uninst-t/game` 成功 | **2026-12-22 回归后仍余**：更新时副本目标文件已是 7.3.0，1262 个 patch 项没有实际下载/应用 hdiff；hk4e 完整安装未重跑。`Games/FileOps.cs` 提供 `FreeBytes`/`HasRoomFor`/`TryLinkOrCopyAsync`（6 例）；上游安装栈三个集成坑：`LauncherConfig` 必须靠 `UpdateLauncherClientMapAsync` 预填、`HoYoPlayService` 是 scoped 必须共用同一个 scope、`StartOrContinueTask` 无 context 时只返回 `Stop` 不执行（先 `CreateContextAsync`）；F34/F35：三处 `Kernel32.CreateHardLink` 被 NTFS 判断挡住，btrfs 上走 `File.Copy` |
| 8 | GameLauncher | 🟡 | **由上游 `GameLauncherPage` 执行**：横幅轮播、「活动/公告/资讯」页签、计时圈、安装/定位游戏按钮、每游戏设置对话框（基本信息/启动设置/自定义背景，原神系另有图形设置与资源管理）。真机：原神、绝区零、星布谷地（`hyg_cn`）三页均正常；启动游戏经 dwproton 实测（F17/F23）；2026-12-22 隔离数据首启原神：前缀目录使用 `hk4e_cn`，未初始化前缀时跳过 HDR 写入（F105），Proton 创建完整 `pfx` 并拉起原神窗口；运行中切到设置页再返回，状态保持运行中且计时继续（F101）；截图 `screenshots/p4-game-launcher.png`、`screenshots/p4-game-launcher-hyg.png`、`screenshots/p4-game-setting-tabs.png` | 安装/更新回归见第 7 行（F110，真实补丁应用未验）；附加程序/包装层已接入（F112，见文末「Linux 新增界面与接线」N2）；调试 shell 已接入（F113，见 N3）；运行环境页与组件管理已接入（F111/F115）；运行期区服切换已接入（F114，见 N4）；`游戏内 Overlay` 见第 13 行 |
| 9 | GameSelector | ✅ | **由上游 `GameSwitcher`/`MainView` 执行**：tile 网格（缩略图 120×120 裁切）、底部渠道页签、搜索与「…」、启动器配置对话框（保存后 `Setting.EnabledLauncherIds` 落库、页签随之变化）；真机截图 `screenshots/p3-game-selector.png`；启动器配置对话框真机验证痕迹是 `Setting.EnabledLauncherIds` 写入 `jGHBHlcOq1,VYTpXlbWo8,umfgRO5gh5` 与底部页签从 1 个变 3 个；2026-12-22 隔离真机打开「查找已安装游戏」（底部放大镜）：快速查找无记录时显示「没有找到游戏资源」，用 KDE 文件夹选择器选 `/home/qie2035/Games` 后列出 `nap_cn` 3.4.0 / `hyg_cn` 1.0.0 / `hk4e_cn` 7.3.0 及体积，关闭未添加；`LauncherConfigView.xaml.cs` 新增 `HasUsableInstallPath`，列表扫描跳过空白/相对/根目录 `InstallPath` | 备注：根目录/空白/相对 `InstallPath` 已在扫描前过滤，避免把空路径当全盘扫描 |
| 10 | GameRecord | 🟡 | **由上游 `GameRecordPage` 执行**：米游社工具箱页真机渲染（登录按钮 + 战绩/绳网月报/式舆防卫战/危局强袭战入口），截图 `screenshots/p4-game-record.png`；服务层与模型层原样编译 | 登录态与真实角色数据未跑（没有可用账号，`R8.1` 冻结登录链路）；图表类展示未逐一验收 |
| 11 | GameSetting | 🟡 | **由上游 `GameLauncherSettingDialog` 执行**：基本信息（图标/名称/定位/卸载/大小/命令行参数/通知开关）、启动设置（启动后动作/CMD 启动/自定义启动程序）、自定义背景（选择 + 音量）、图形设置与资源管理（原神系）。真机三页签逐页截图 `screenshots/p4-game-setting-tabs.png`、`screenshots/p4-game-setting-start.png`、`screenshots/p4-game-setting-background.png`；`F67` 修复后翻页正常；2026-12-20 过场动画资源管理页经 X11 消息桥加载 310/310 条资源、标题正确；删除一集（51 个 `.usm`、8.45 GB）后进程存活、页面刷新 259/310，`CutsceneBlockList.jsonl` 写入 51 项（测试后已从备份恢复；`status.md` F103、`patches.md` P39）；2026-12-21 窗口关闭修复后，系统标题栏关闭按钮与 Alt+F4 均能关闭资源管理窗口且主进程存活（`status.md` F104、截图 `screenshots/cutscene-window-close.png`）；2026-12-22 真机回归过场动画更新：删去 `Video_Reunion_73.usm` 后资源管理页显示待下载 64.5 MB（2 项），应用后「更改已完成」、58/310、9.21 GB，文件 SHA-256 与备份一致；把 `base_res_version_hash` 改为全 0 后重启按钮显示「热更新」，恢复后回到「开始游戏」；2026-12-22 修复 B12：设置对话框打开时关闭资源窗口不再崩溃（F117，Uno fork `63eee8d7`，P40） | 图形设置页只在已安装客户端时可用（`p4-install` 未完成）；HDR 亮度曲线依赖 jxrlib，仍缺 |
| 12 | GamepadControl | 🟡 | `Gamepad/SdlGamepads.cs`（`Silk.NET.SDL`：设备发现、`IsController` 判定、共享 init）+ `GamepadGuideService.cs`（Guide/Back/Misc1 → 组合键，8 ms 轮询可取消）、`VirtualKeyboard.cs`（`/dev/uinput` 建虚拟键盘：UI_SET_EVBIT/KEYBIT、UI_DEV_SETUP 92 字节结构、write 单事件）、`GamepadHost.cs` + `GamepadSettings`（KVT 三行：Enabled/GuideKeys/ShareKeys，默认 meta / print）；设置页「手柄」区（截图 `screenshots/gamepad-settings.png`）；单测 5 例 + `STARWARD_UINPUT=1` 门控的真机注册验证（EVIOCGBIT 查回 KEY_A）+ `STARWARD_GAMEPAD=1` 门控的 SDL 发现验证，全过 | 真机只用**虚拟手柄**验过（`tools/virtual-gamepad.py`）：SDL 认出 `Starward Virtual Pad`，应用日志 `gamepad reader started on SDL device 0`；组合键→虚拟键盘的回放仍只在单测层面，真桌面/游戏接受程度未验；物理手柄的 Guide 键在内核层常被其它进程独占，未验；热插拔未做 |
| 13 | Overlay | 🚫 | — | 游戏内网页覆盖层无等价实现；gamescope/MangoHud 只是帧率叠加（D11） |
| 14 | Passport | 🟡 | 回调解析 `Passport/HypLoginCallback.cs`（`starward-hyp-login:` 与 https 回调两种形态、%xx 解码），单测 `HypLoginCallbackTests`(6)；`HypLoginPage` 能渲染短信/密码/协议表单（截图 `screenshots/hyp-login.png`）；2026-12-22 修复 `HypLoginWindow`：窗口 520×740、WebView 不再被初始 `Collapsed` 卡住，登录页正常渲染；Uno P3 XHR 桥（fork `9042168a`）把页面 XHR 经 `unoWebView` 消息转给 `WebResourceRequested`，隔离真机注入测试 XHR `GET https://hyp-api.mihoyo.com/index.html` 返回 200/1574 字节（F107）；`fetch` 桥见 P3 | **真实登录未验**：短信/密码提交与 `WebResourceRequested` 响应捕获尚未用账号跑通；登录类按 `requirements.md` R8.1/R8.5 冻结。**历史方案注记**：WebKitGTK 无法在保持 URL/Origin 不变的前提下替换响应；本行当前可打开登录页并桥接 XHR，但不能据此认定真实登录可用；若解冻需 C# 原生 HYP 客户端或取得重新批准；issue 草稿 [`issues/webkitgtk-resource-replacement.md`](issues/webkitgtk-resource-replacement.md) |
| 15 | PlayTime | ✅ | `PlayTime/PlayTimeService.cs`；启动器接入会话记录；5 例单测 | 口径差异：Linux 以进程生命周期为会话（上游看光标/焦点） |
| 16 | RPC | ✅ | **上游 RPC 子系统在 Linux 上跑通（2026-12-15）**：`Features/RPC/RpcService.cs`（自启 `Program.Main` 的 `rpc` 子进程，无 `runas`）、`RpcRunner.cs`（Kestrel Unix domain socket `$XDG_RUNTIME_DIR/starward/rpc-<SessionId>-<版本>.sock`，0600）、`UnixSocketConnectionFactory.cs`（客户端连同一 socket）；单实例另由 `App.xaml.cs` 的 `AppInstance` 负责。真机（隔离数据副本 + `7.2.0→7.3.0` fixture）：点「预下载」→ 对话框（下载 9.78 GB）→「开始预下载」→ RPC 子进程启动、`ChunkPredownloadStep` 下载 96 个 patch 文件、UI 进度 0.1%→0.5%、`ldiff/*.tmp` 落盘（约 56 MB）→ 暂停（文件 44.5 MB 停止增长，UI「已暂停」）→ 继续（字节数恢复增长，仍是同一 RPC 子进程）；临时 gRPC 客户端另验 Unary/ServerStreaming 与错 token 401 | 9.78 GB 预下载全程已由用户真机跑完（2026-12-16 确认）；Post 配置键（`predownload`）写入未单独核对；安装/修复/更新/卸载已通过同一 RPC 真机回归（F110，真实补丁应用未触发）；`Shutdown`/`GetRpcServerInfo` 等余下 RPC 方法未逐条对照 |
| 17 | Screenshot | ✅ | **由上游 `ScreenshotPage` 执行**：多选/批量转换/管理截图文件夹工具栏真机渲染，截图 `screenshots/p4-screenshot-page.png`；XDG portal 截图链路已在真机验证（`Capture/ScreenshotPortal.cs`）；「打开文件夹」走 P8（Uno `b8883d31`） | 批转/上传等外围操作未逐一验收；真机截图 `screenshots/p4-file-save-dialog.png`（GTK「Choose where to save the file」，原生保存对话框可用） |
| 18 | SelfQuery | ✅ | **由上游 `SelfQueryPage` 执行**：账号记录页真机渲染（「输入 URL」+ 记录列表下拉），截图 `screenshots/p4-self-query.png`；服务层原样编译，6 例单测 | 整月重取依赖真实账号才可端到端验证 |
| 19 | Setting | ✅ | `Features/Setting/`（关于/常规/下载/文件管理/游戏截图/键盘快捷键/手柄增强/高级/工具箱九个分区，真机逐页切换；九个分区均为上游 XAML 直接编译，无 Linux 删减项）；`Interop/AutostartRegistration.cs` 登录自启（5 例测试，真机隔离 XDG 验证写入 `autostart/com.starward.linux.desktop`）；2026-12-22 核对上游 `Features/Setting` 与 `Lang` 资源，无 JSON 配置导入/导出入口 | 备注：真机截图 `screenshots/p4-app-setting.png`（上游「应用设置 / 关于」页，版本号取自程序集）；原「JSON 配置导入导出未迁」条目经源码核对不成立，已删除 |
| 20 | Update | ✅ | `Update/AurPackageClient.cs`、`UpdateChecker.cs`（AUR RPC 版本对比 + 提示）、8 例单测 | 自更新交给 pacman（`requirements.md` `R4.10`）：上游 `Features/Update` 的 Windows 自更新路径缝掉，只留「查询 AUR 版本 + 提示升级命令」 |
| 21 | UrlProtocol | ✅ | `src/Starward.Linux/Interop/UrlSchemeRegistration.cs`：解析 `starward://` 与 `starward-hyp-login://`，注册写 XDG `.desktop` + `mimeapps.list`；`LinuxEntryPoint.Run` 启动时调用 `LinuxStartup.RegisterUrlSchemes()` 并刷新 `mimeinfo.cache`；`packaging/aur/starward.desktop` 声明两个 scheme 的 `MimeType`；`UrlSchemeRegistrationTests`、`UrlSchemeArgumentsTests` 覆盖 | **生产注册、MIME 与端到端激活已接通（F106）**：2026-12-22 隔离 XDG 实测两个 scheme 在 mimeapps/mimeinfo 均指向 `com.starward.linux.desktop`；`xdg-mime query default starward` 与 `gio mime x-scheme-handler/starward` 返回该 desktop；主实例运行时第二实例携带 `starward-hyp-login://thirdLogin?...` 在 1.0 s 内以 0 退出，主实例处理并记录 `Handling starward-hyp-login URL`；带 URL 冷启动同样处理；`AppInstance_Activated` 改跨平台解析，`starward://` 调 `UrlProtocolService.HandleUrlProtocolAsync`、`starward-hyp-login://` 发 `HypThirdPartyLoginMessage`；测试 392/392。HYP 登录窗口初始化问题已修（F107）；真实登录回调未验 |
| 22 | ViewHost | ✅ | **窗口部分由上游 `MainWindow`/`MainView` 执行**（真机渲染，截图 `screenshots/upstream-shell.png`；`WindowBase`/`MainWindow` 的 Linux 缝见 `porting-ledger.md` §2.7）；托盘仍由移植侧实现：`Tray/StatusNotifierItemHost.cs`（SNI）、`Tray/DbusMenuHost.cs`（`com.canonical.dbusmenu`：GetLayout/GetProperty/GetGroupProperties/Event/EventGroup/AboutToShow(+Group)/Properties/Introspect）、`SecondaryWindow`（独立窗口内同页同参数，双窗口实测通过，截图 `screenshots/second-window.png`）；真机 `registered=True`，菜单点击「设置」跳到设置页（`screenshots/tray-menu-action.png`）、「退出」结束进程；单测 `DbusMenuHostTests`(5)；窗口内 WebView 已实测：`SecondaryWindow.Open(typeof(HypLoginPage))` 的第二窗口里 SDK 页面正常渲染（截图 `screenshots/second-window-webview.png`，左侧还能看到 MangoHud 叠加，证明 HUD 透传同时生效） | — |
| 23 | Widget | ✅ | `Widget/WidgetCardRenderer.cs`（600×608 2x，按游戏布局差异）、预览 `screenshots/widget-skia.png` / `screenshots/widget-skia-zzz.png` | zzz 的 survey/active 特色块、`zzz-letter` 水印、真实图标资源 |

## 汇总

| 状态 | 数量 | 项目 |
|---|---|---|
| ✅ | 18 | B1–B4、1、2、4、6、9、15、16、17、18、19、20、21、22、23 |
| 🟡 | 8 | 3、5、7、8、10、11、12、14 |
| ⛔ | 0 | — |
| 🚫 | 1 | 13 |

> 合计 27 行（4 基类 + 23 功能）。计数以行内标记为准，上表随每行状态变动同步更新；若数字与行不一致，以行为准并修数字。

## Linux 新增界面与接线（不计入 27 行汇总）

这些是 `requirements.md` 约定、但不在上游 23 个功能目录里的 Linux 特有页面或接线。状态沿用上表标记。平台代码和单测存在不等于用户入口已可用。

| # | 能力 | 状态 | 现状与证据 | 缺口 |
|---|---|---|---|---|
| N1 | 运行环境页（`R10.1`–`R10.3`） | 🟡 | **已接入导航与页面**（F111/F115/F118）：`Runtime/RuntimeEnvironmentService.cs`、`Runtime/MangoHudProbe.cs`、`Features/Setting/RuntimeEnvironmentPage.xaml(.cs)`，入口在左侧导航「设置」上方；运行时列表（Proton/兜底/自定义）、默认运行时下拉、HUD 与 Proton 日志全局开关、prefix 只读总览、重建/清理（二次确认，运行中拒绝）、复制诊断命令；F115 增加组件源与安装（Proton/DXVK/VKD3D）、版本启用/删除、自定义 runner 添加/删除、托管运行时删除，fallback 启动前注入组件 DLL 并设置 `WINEDLLOVERRIDES`，`ProtonSession` 按 RunnerKind 构造 env；F118 重构为摘要卡/安装进度卡/组件常驻/启动选项/前缀菜单/高级折叠。测试 435/435；`dotnet build Starward.slnx` 0 错误。2026-12-22 隔离数据真机：页面正常渲染（截图 `screenshots/runtime-environment-page.png`）；开关/默认运行时/诊断命令/重建/清理均验证通过；`screenshots/runtime-environment-m4.png` 显示组件区、自定义 runner 表单和版本行；添加并删除自定义 runner（`custom-runners.json` 写回 `[]`），默认设 `umu-run` 后显示组件源，保存 Proton 来源写入 `Settings.RunnerSource.Proton`，假 DXVK 3.0 版本行激活写入 `Settings.ComponentVersion.Dxvk=3.0`。 | **未验**：GitHub 匿名 API 限流（`API rate limit exceeded for 104.28.166.48`，界面正确显示错误）导致真实 Proton/DXVK/VKD3D 下载安装未端到端；`MangoHud`/`PROTON_LOG` 仅验证设置与命令构造，未实际启动游戏；protonfixes 全局开关与每游戏 HUD 未实现；无上游页面，属 Linux 新增界面（`ui-spec.md` §2） |
| N2 | 附加程序与包装层（`R9.1`–`R9.2`） | ✅ | **已接入「游戏设置 → 兼容启动 / 附加程序」**（F112/F118）：`Games/GameWrapper.cs` 持久化每游戏包装层（无/gamescope/gamemoderun/自定义 argv 前缀），`Games/ExtraProgram.cs` 按游戏存储（名称/路径/参数/工作目录/时机/继承 env/启用），`Games/ExtraProgramLauncher.cs` 以精确路径白名单和同 prefix 环境启动；`GameLaunchService` 应用包装层并在游戏进程出现后派生 `AfterGameStart` 程序，另提供手动同环境启动。`GameLauncherSettingDialog` 把包装层下拉、额外参数/自定义命令放在「兼容启动」页，附加程序列表、添加表单与文件/文件夹选择器放在「附加程序」页。测试 435/435（`GameWrapperTests`、`ExtraProgramConfigurationTests`）；2026-12-22 隔离数据真机：手动启动附加程序出现成功提示，`game-wrappers.json` 落盘；自定义包装脚本收到 Proton 命令并成功拉起 `hyg_cn`（前缀创建、`PetitPlanet.exe` 进程出现），`AfterGameStart` 程序在进程出现后约 10 s 派生（`Started extra program ... after game start.`）；`gamescope` 真机进程 `gamescope -- dwproton/proton waitforexitandrun .../PetitPlanet.exe` 出现嵌套游戏窗口「星布谷地」并显示协议页；`gamemoderun` 真机启动后游戏进程环境含 `LD_PRELOAD=libgamemodeauto.so.0`、`WINE_LD_PRELOAD=libgamemodeauto.so.0`，`PetitPlanet.exe` 正常出现 | 备注：隔离路径需含数字（dwproton protonfixes 取 `STEAM_COMPAT_DATA_PATH` 末段数字）；gamescope/gamemoderun 均已真机启动，自定义包装亦已真机验证 |
| N3 | 调试 shell（`R9.3`） | ✅ | **已接入游戏页**（F113/F118）：右侧栏 chip 仅在 `GameIsRunning` 显示（竞态下仍给「游戏未运行」提示）；`OpenDebugShellAsync` 经 `GameLaunchService.StartDebugShell` 以同一 runner/env/prefix 与游戏目录拉起终端，复用 `DebugShell.Resolve`/`BuildArguments`。修复 GNU env 的 `-u` 顺序。测试 435/435；2026-12-22 隔离真机启动 `hyg_cn` 后点击按钮，Konsole 与 bash 持续运行，`/proc/<bash>/cwd` 为游戏目录、`STEAM_COMPAT_*` 指向隔离 prefix 且移除 `MANGOHUD`/`UMU_ID`/`WINEPREFIX`，截图 `screenshots/debug-shell.png` | 仅 konsole 真机验证，其它终端按 argv 构造单测；无上游页面，属 Linux 新增界面（`ui-spec.md` §6） |
| N4 | 运行期区服切换（`R7.2`–`R7.4`） | ✅ | **已接入游戏页**（F114/F118）：`Games/RuntimeChannelSwitch.cs` 对 `hk4e/hkrpg/nap` 的国服/B 服客户端开放，调用 `GameConfigIni.SetChannel` 只改 `channel` 一行并备份，同 prefix 有进程时拒绝，官服 → B 服缺 `sdk_version` 时提示「安装 B 服客户端」而不阻断；`GameLauncherPage` 右侧栏为带图标与「官服/B 服」文字的 chip，`ContentDialog` 显示当前值、目标下拉、说明、SDK 提示与错误，成功后 toast 并刷新。测试 435/435；2026-12-22 隔离真机：`channel=14 → 1` 与 `1 → 14` 均成功并各生成备份，缺 SDK 提示出现，伪造同 prefix 进程时拒绝且配置未改，截图 `screenshots/runtime-channel-switch.png` | `hkrpg`/`nap` 未逐游戏真机切换（同一实现）；运行中拦截用伪造 prefix 进程验证，未用真实游戏进程；无上游页面，属 Linux 新增界面（`ui-spec.md` §4） |
| N5 | 打开文件夹（跨功能） | ✅ | Uno fork `b8883d31` 在 Skia 实现 `LaunchFolderAsync` 两重载（`xdg-open`，P8）；上游 14 处调用（背景、抽卡、截图、文件管理等）共享该入口；2026-12-22 探针调用两重载均返回 true（F108） | `FolderLauncherOptions.ItemsToSelect` 无等价能力，只打开所在文件夹 |

## 更新方式

1. 完成一项 → 改该行状态，把证据写进「已落地 / 证据」列（提交号、单测名、截图文件名、F 编号）。
2. 有新缺口 → 写进该行「缺口」列，并在 `status.md` 的「现行实测事实索引」记一条。
3. 平台不提供 → 标 🚫 并写明替代手段，不允许写"以后再说"。
