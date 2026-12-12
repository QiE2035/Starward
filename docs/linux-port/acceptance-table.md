# 功能面验收表

> **唯一职责**：回答“这个功能在 Linux 上是否可用、靠什么可用、缺什么”。
> **不负责**：移植完成度（见 [`porting-ledger.md`](porting-ledger.md)）、需求口径（见 [`requirements.md`](requirements.md)）、进度（见 [`status.md`](status.md)）。
> 更新时机：功能行为、替代手段或缺口变化时。

验收对象：`src/Starward/Features/` 下 **23 个功能目录 + 4 个基类文件**（口径见 `requirements.md` R5）。

> 2026-12-09 口径：上游 274 `.cs` + 88 `.xaml` **全部纳入编译**，spike 构建的默认入口是上游 `MainWindow`，本表各行提到的页面都已是上游代码。
> 因此本表的判定标准回到“**真机上上游代码的行为**是否可用”；仍以手写临时页取证的行会在“已落地/证据”列写明，随 `M6` 删 head 而失效。
> 移植完成度只看 `porting-ledger.md`。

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
| B1 | `PageBase.cs` | ✅ | `src/Starward.LinuxApp/Pages/PageBase.cs` | `OnNavigatedTo` 走 `PageNavigation.Resolve`，提供 `CurrentGameId/CurrentGameBiz/HasGame/UnloadCancellationToken`；`LauncherPage` 已继承 |
| B2 | `WindowBase.cs` | ✅ | `src/Starward.LinuxApp/Pages/WindowBase.cs` | 无 HWND/DWM：`Show/Hide/CenterInScreen` 用 `AppWindow` + `DisplayArea`，`UIScale` 取 `XamlRoot.RasterizationScale` |
| B3 | `ContentDialogBase.cs` | ✅ | `src/Starward.LinuxApp/Pages/ContentDialogBase.cs` | 默认主按钮；无窗口级 owner 依赖 |
| B4 | `GameFeatureConfig.cs` | ✅ | `src/Starward.Linux/Games/GameFeatureCatalog.cs` | 改按 `GameBiz` 分派（上游按不可读的 store id），页面用 `GamePage` 枚举；13 个单测 |

## 功能（23 项）

| # | 功能 | 状态 | 已落地 / 证据 | 缺口 |
|---|---|---|---|---|
| 1 | Background | ✅ | `Background/BackgroundService.cs`（内容哈希去重、KVT 记录当前）、设置页「首页背景」区块、7 例单测 | 视频背景不支持（已写进代码注释与界面文案） |
| 2 | CloudGame | ✅ | `Games/CloudGameService.cs`（三条官方云游戏页 URL、`/proc` 进程探测）+ 启动器「云游戏」按钮（portal 开网页），7 例单测，截图 `screenshots/cloud-game.png` | 真机已验：`STARWARD_PROBE=cloud STARWARD_PROBE_CLOUD=1` 触发按钮回调，`org.freedesktop.portal.OpenURI` 返回成功并记日志 `opened the cloud game page https://ys.mihoyo.com/cloud/#/download`，默认浏览器是 `microsoft-edge.desktop`；云游戏客户端在 Linux 不存在，`/proc` 探测恒 false 属平台事实（只开网页版） |
| 3 | Codec | 🟡 | `Imaging/Thumbnailer.cs`、`ImageEffects.cs`（模糊/裁剪/压暗）、`WidgetCardRenderer` 共用；**游戏图标改为从启动器 API 拉取并缓存**：`Games/GameIconService.cs`（`GetAsync(GameInfo)`、md5 旁车判新旧、临时文件+Move 原子写、失败只 WARN 不抛；`GameIconServiceTests`(7) 含 `STARWARD_LIVE=1` 真机用例，实测 5 个游戏各下到 96×96 PNG），启动器详情区显示真实图标（截图 `screenshots/launcher-icon.png`）；HDR 亮度对话框的 JXR 依赖已定为构建期转 PNG（F28） | 上游 56 处 Win2D effect 链未逐条重画；`GenshinHDRLuminanceSettingDialog` 依赖 jxrlib（未装） |
| 4 | Database | ✅ | `Data/StarwardDatabase.cs`（PRAGMA 迁移、Dapper 类型映射、KVT、备份）；与上游同表结构 | — |
| 5 | Gacha | 🟡 | `Gacha/UigfImporter.cs`、`Gacha/UigfExporter.cs`、`Gacha/GachaStatistics.cs`、`Gacha/GachaChartRenderer.cs`、`Gacha/GachaUrlReader.cs`、`Gacha/GachaFetchService.cs`；`Pages/GachaPage.xaml(.cs)` 导入/导出/账号列表/「统计图」按钮；单测 `GachaStatisticsTests`(7)、`UigfImporterTests`(7)、`UigfExporterTests`(4)、`GachaFetchTests`(7)；截图 `screenshots/gacha-import.png`、`screenshots/gacha-export.png`、`screenshots/gacha-chart-page.png`、`screenshots/gacha-chart-live.png`、`screenshots/gacha-sync.png`（真机从缓存读到链接→接口判 authkey 过期并显示提示） | 抽卡链接已从游戏内浏览器缓存读取（不依赖 WebView，`<Data>/webCaches/*/Cache/Cache_Data/data_2`）；**尚未抓到新记录**：本机缓存里的 authkey 是 2026-12-05 的，已被接口拒绝，需要先在游戏内重开一次抽卡记录页；统计为「每卡池 抽数/五星数/均抽」，另有「五星记录」分栏（`Gacha/GachaPity.cs`：每个五星落在第几抽、均抽、当前垫抽，单测 `GachaPityTests`(5)，截图 `screenshots/gacha-pity.png`）；趋势折线图已做（`Gacha/GachaTrend.cs` 按天×卡池聚合 + `GachaTrendRenderer` 折线/图例/峰值轴，`GachaTrendTests` 5 例，产物 `screenshots/gacha-trend.png` 与真机 `screenshots/gacha-trend-live.png`，账号卡「趋势图」按钮写 `<data>/gacha-charts/<游戏>-<uid>-trend.png`）；星穹铁道卡池 id **已保真**：`UigfStarRailArchive` 用 `StarRailGachaItem` 反序列化，`gacha_id` 落 `StarRailGachaItem.GachaId`（缺字段则为 0 = 卡池未知），导出也会写回 `gacha_id`（`UigfImporterTests` 2 例 + `UigfExporterTests` 1 例） |
| 6 | GameAccount | ✅ | `Accounts/GameAccountRepository.cs`、`GameAccountService.cs`；真机 1,543,004 字节 `user.reg` 捕获→切换→恢复字节一致；3 例转义键名单测 | — |
| 7 | GameInstall | 🟡 | **直接托管上游安装栈**：`GameInstall/GameInstallHost.cs` 用 DI 装 `AddStarwardGameInstall()`（`Starward.GameInstall` 在 Linux 上 0 错编译，csproj 注释本就要求跨平台可构建），`GameInstall/InstallService.cs` 提供 `InitializeAsync/StartAsync/PrepareAsync/Pause/Stop/Find/All` + `InstallSnapshot.Describe()`；启动器页「安装到 + 安装/更新 + 暂停 + 停止 + 进度行」；`GameInstall/GameInstallPlanner.cs` 本地 `config.ini` × 服务端包信息出计划（`GameInstallPlannerTests` 13，含 `STARWARD_LIVE=1`）；**真机跑通下载阶段**：`[PrepareStep]` → `[GameChannelSdkStep] SDK resource is null, skip.` → `[ChunkInstallStep] Start downloading 2974 chunk files, network: 146431312377 bytes`，35 s 落盘 331 MB、进度行显示 `Downloading · 0.2% · 235.1 MiB/136.37 GiB`（截图 `screenshots/install-page.png`，日志 `docs/linux-port/logs/install-2026-12-07.log`）；`GameInstall/InstallServiceTests` 2 例（`STARWARD_LIVE=1` 门控）、`UninstallTests` 3 例（含截图备份与目录不存在）；启动器页「卸载」带确认框，真机探针删掉 `/tmp/uninst-t/game` 成功 | **未跑完整个 146 GB 流程**：解包/校验/`GameFileDatabase` 完整性修复/语音包/目录迁移/卸载等后续 step 未在 Linux 上验完；`Games/FileOps.cs` 提供 `FreeBytes`/`HasRoomFor`/`TryLinkOrCopyAsync`（6 例） | 上游安装栈三个集成坑：`LauncherConfig` 必须靠 `UpdateLauncherClientMapAsync` 预填、`HoYoPlayService` 是 scoped 必须共用同一个 scope、`StartOrContinueTask` 无 context 时只返回 `Stop` 不执行（先 `CreateContextAsync`）；F34/F35：三处 `Kernel32.CreateHardLink` 被 NTFS 判断挡住，btrfs 上走 `File.Copy` |
| 8 | GameLauncher | 🟡 | `Pages/LauncherPage`：扫描、选游戏、切服、选 runner、HUD 开关、启动、附加程序、调试终端、公告按钮（→ `NoticesPage`，传当前 `GameBiz`）；`Runtime/*` 三件套真机拉起原神（F23） | 公告面板已做：`Pages/NoticesPage` 用 `LocalContentHost.StartProxy` 把 `sdk.mihoyo.com` 的公告页反代到回环（源改写 + 全量转发），官方 SDK 页面正常渲染，截图 `screenshots/notices-page.png`（无账号时页面自己显示「暂无公告」）；启动进度与退出码判定按进程观测，未做完整状态机 |
| 9 | GameSelector | 🟡 | **由上游 `GameSwitcher`/`MainView` 执行**：真机外壳里游戏切换栏（星布谷地/原神/绝区零/原神/崩坏3）由上游 XAML 渲染，点击可切换横幅与选中框；已安装条目由上游 `GameEntryService.GetInstalledEntries()` 读出（探针日志 `installed entries=1 [1Z8W5NHUQb/hyp_cn -> …]`）。旧的 `Games/GameSelector.cs` 退为临时壳。截图 `screenshots/upstream-shell.png` | 未接「查找已安装游戏」对话框的真机路径；指针事件在本机 X11 下偶发丢失（见 `status.md` §3.5） |
| 10 | GameRecord | 🟡 | `GameRecord/GameRecordService.cs`（三游戏角色/便笺/本期战绩：`GetSpiralAbyssAsync`/`GetForgottenHallAsync`/`GetShiyuDefenseAsync`，Hyperion+Hoyolab 双通道，设备指纹存 KVT `GameRecord.DeviceInfo`）；`GameRecord/RecordReport.cs` 把模型摊成「标题 + 周期 + 标签/数值」行（`RecordBoard`/`RecordRow`，`ForSpiralAbyss`/`ForForgottenHall`/`ForShiyuDefense`）；`Pages/GameRecordPage.xaml(.cs)` Cookie 输入 + 角色列表 + 便笺 + 本期战绩分栏；单测 `GameRecordServiceTests`(11) + `RecordReportTests`(8)；截图 `screenshots/game-record.png`、`screenshots/game-record-boards.png`（版式，示例数据） | 真实 Cookie 下的角色列表/便笺/战绩仍未跑（没有可用账号）；深境螺旋之外的图表（伤害曲线、词缀统计）未做，只保留数值行；上游 Those 页面里 52 处 WebView 依赖仍要等内容源 |
| 11 | GameSetting | 🟡 | **由上游 `GameSettingPage` 执行**（`STARWARD_PROBE=upstream-page` 真机渲染，截图 `screenshots/upstream-game-setting.png`）：分辨率/全屏读 `user.reg` 三个 DWORD 并回填界面，改值后按上游自己的 `ApplySettingCommand` 写回（实测 1600×900 窗口化，文件与回读一致）；HDR 区域如实显示「当前显示器不支持 HDR」（Skia 后端报 SDR，见 `porting-ledger.md` §2.7）。单测：`GraphicsSettingTests`(9)、`VoiceLanguageSettingTests`(8)。未完成：HDR 亮度曲线依赖 jxrlib（未装）、星铁 `FPS`/绝区零前缀未真机、语音语言下拉未做交互验证；此前用临时页面取得的 `launcher-graphics.png`/`voice-language.png` 证据作废（页面已由上游替换） |
| 12 | GamepadControl | 🟡 | `Gamepad/SdlGamepads.cs`（`Silk.NET.SDL`：设备发现、`IsController` 判定、共享 init）+ `GamepadGuideService.cs`（Guide/Back/Misc1 → 组合键，8 ms 轮询可取消）、`VirtualKeyboard.cs`（`/dev/uinput` 建虚拟键盘：UI_SET_EVBIT/KEYBIT、UI_DEV_SETUP 92 字节结构、write 单事件）、`GamepadHost.cs` + `GamepadSettings`（KVT 三行：Enabled/GuideKeys/ShareKeys，默认 meta / print）；设置页「手柄」区（截图 `screenshots/gamepad-settings.png`）；单测 5 例 + `STARWARD_UINPUT=1` 门控的真机注册验证（EVIOCGBIT 查回 KEY_A）+ `STARWARD_GAMEPAD=1` 门控的 SDL 发现验证，全过 | 真机只用**虚拟手柄**验过（`tools/virtual-gamepad.py`）：SDL 认出 `Starward Virtual Pad`，应用日志 `gamepad reader started on SDL device 0`；组合键→虚拟键盘的回放仍只在单测层面，真桌面/游戏接受程度未验；物理手柄的 Guide 键在内核层常被其它进程独占，未验；热插拔未做 |
| 13 | Overlay | 🚫 | — | 游戏内网页覆盖层无等价实现；gamescope/MangoHud 只是帧率叠加（D11） |
| 14 | Passport | ⛔ | 回调解析 `Passport/HypLoginCallback.cs`（`starward-hyp-login:` 与 https 回调两种形态、%xx 解码），单测 `HypLoginCallbackTests`(6)；`HypLoginPage` 能渲染短信/密码/协议表单（截图 `screenshots/hyp-login.png`）；`WebResourceRequested` 对本地 bundle 的供给机制见 `patches.md` P1/P3（Uno fork 真机可用） | **平台能力缺口，2026-12-07 搁置**：Windows 的 `HypLoginWindow` 导航到真实源、由 WebView2 在同一 URL 内替换响应，页面因此与 API 同源；WebKitGTK 无等价能力（`send-request` 已移除、自定义 scheme 只对自定义 scheme 生效），我们只能改写到回环 → 页面 origin 变化 → Cookie/Referer/安全上下文全部错位，短信登录时报「网络请求异常」。补 CORS 头只能救整站反代，救不回依赖同源状态的 SPA。上游 issue 正文：`webkitgtk-issue.md`（待提交）。**按 `requirements.md` `R8.1`/`R8.3`/`R8.5` 冻结，不写替代实现**；若解冻，唯一路线是 C# 原生调 `hyp/hyp-connect`（`Starward.Core/Passport/PassportClient.cs` 现只有 token 交换，登录端点需自行实现），且须先取得重新批准 |
| 15 | PlayTime | ✅ | `PlayTime/PlayTimeService.cs`；启动器接入会话记录；5 例单测 | 口径差异：Linux 以进程生命周期为会话（上游看光标/焦点） |
| 16 | RPC | ✅ | `Interop/SingleInstanceService.cs`（Unix socket 单实例 + 命令行转发） | 上游的 RPC 服务端能力未逐条对照 |
| 17 | Screenshot | ✅ | `Capture/ScreenshotPortal.cs`、`Screenshot/ScreenshotService.cs`；真机非交互截图 246–294 ms、归档 + 缩略图（F27） | 批转/上传等外围操作未逐一验收 |
| 18 | SelfQuery | ✅ | `SelfQuery/SelfQueryService.cs`（复用上游 HTTP 客户端）、`Pages/SelfQueryPage`；6 例单测、截图 `screenshots/selfquery-page.png` | 整月重取依赖真实账号才可端到端验证 |
| 19 | Setting | 🟡 | `Pages/SettingsPage`（版本与更新/系统集成/数据与日志/启动与记录/首页背景/手柄六个分区）；`Interop/AutostartRegistration.cs` 登录自启（5 例测试，真机隔离 XDG 验证写入 `autostart/com.starward.linux.desktop`） | 设置项未逐条对照上游清单；JSON 配置导入导出未迁 |
| 20 | Update | ✅ | `Update/AurPackageClient.cs`、`UpdateChecker.cs`（AUR RPC 版本对比 + 提示）、8 例单测 | 自更新交给 pacman（`requirements.md` `R4.10`）：上游 `Features/Update` 的 Windows 自更新路径缝掉，只留「查询 AUR 版本 + 提示升级命令」 |
| 21 | UrlProtocol | ✅ | UrlScheme 注册写 `.desktop` + `mimeapps.list`（不调 `xdg-mime`） | — |
| 22 | ViewHost | 🟡 | **窗口部分由上游 `MainWindow`/`MainView` 执行**（真机渲染，截图 `screenshots/upstream-shell.png`；`WindowBase`/`MainWindow` 的 Linux 缝见 `porting-ledger.md` §2.8）；托盘仍由移植侧实现：`Tray/StatusNotifierItemHost.cs`（SNI）、`Tray/DbusMenuHost.cs`（`com.canonical.dbusmenu`：GetLayout/GetProperty/GetGroupProperties/Event/EventGroup/AboutToShow(+Group)/Properties/Introspect）、`SecondaryWindow`（独立窗口内同页同参数，双窗口实测通过，截图 `screenshots/second-window.png`）；真机 `registered=True`，菜单点击「设置」跳到设置页（`screenshots/tray-menu-action.png`）、「退出」结束进程；单测 `DbusMenuHostTests`(5) | — | 窗口内 WebView 已实测：`SecondaryWindow.Open(typeof(HypLoginPage))` 的第二窗口里 SDK 页面正常渲染（截图 `screenshots/second-window-webview.png`，左侧还能看到 MangoHud 叠加，证明 HUD 透传同时生效） |
| 23 | Widget | ✅ | `Widget/WidgetCardRenderer.cs`（600×608 2x，按游戏布局差异）、预览 `screenshots/widget-skia.png` / `screenshots/widget-skia-zzz.png` | zzz 的 survey/active 特色块、`zzz-letter` 水印、真实图标资源 |

## 汇总

| 状态 | 数量 | 项目 |
|---|---|---|
| ✅ | 17 | B1–B4、1、2、4、6、9、15、16、17、18、20、21、22、23 |
| 🟡 | 8 | 3、5、7、8、10、11、12、19 |
| ⛔ | 1 | 14（平台能力缺口，登录冻结） |
| 🚫 | 1 | 13 |

> 合计 27 行（4 基类 + 23 功能）。计数以行内标记为准，上表随每行状态变动同步更新；若数字与行不一致，以行为准并修数字。

## 更新方式

1. 完成一项 → 改该行状态，把证据写进「已落地 / 证据」列（提交号、单测名、截图文件名、F 编号）。
2. 有新缺口 → 写进该行「缺口」列，并在 `status.md` 的「现行实测事实索引」记一条。
3. 平台不提供 → 标 🚫 并写明替代手段，不允许写"以后再说"。
