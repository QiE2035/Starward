# 运行时与游戏启动（dwproton 第一优先）

> **唯一职责**：说明当前如何探测 runner、构造 Proton 会话并拉起游戏，以及哪些运行时能力仍是目标口径。
> **不负责**：功能验收（见 [`acceptance-table.md`](acceptance-table.md)）、界面结构（见 [`ui-spec.md`](ui-spec.md)）、依赖补丁（见 [`patches.md`](patches.md)）、当前阻塞与进度（见 [`status.md`](status.md)）。
> 更新时机：运行时行为、env/argv、进程观测或 prefix 布局变化时。

最后更新：2026-12-22。

> **状态说明**：本文区分「当前实现」与「目标口径」。截至 2026-12-22，Proton 直连、系统 wine / umu-run / 自定义 runner 与组件管理均已实现（F115）；运行环境页已接入（F111/F115），全局 HUD / `PROTON_LOG` 开关与默认运行时已接入启动链；附加程序/包装层已接入（F112），自定义包装与 `AfterGameStart`/手动附加程序已隔离真机验证；调试 shell 已接入游戏页（F113），隔离真机验证同环境终端；运行期切服已接入游戏页（F114）。组件真实下载因 GitHub 匿名 API 限流未端到端验证，缺口见 `acceptance-table.md` 的「Linux 新增界面与接线」。

---

## 1. 口径

- **dwproton 第一优先，且是唯一必须保证跑通的运行时**；系统 wine / umu-run / 自定义 runner 按 `requirements.md` R6.1 保留为兜底，已接入探测、默认运行时解析与 `ProtonSession` 启动链（F115，R16.5）。
- **Proton 负责**：前缀创建、DXVK/VKD3D 落盘、盘符（`c:` / `z:`）、`steam.exe` 作为启动者（反作弊第二关）。
- **我们负责**：构造 env、拉起进程、进程观测、注册表/账号读写、HUD 透传、界面。
- **HUD 不是 Proton 能力**：`MANGOHUD` / `MANGOHUD_CONFIG` 只是传给宿主 MangoHud 的 Vulkan 隐式层，默认关闭；`GameLaunchService` 在 `Settings.EnableMangoHud` 开启且 `MangoHudProbe.IsAvailable()` 为真时透传 `MANGOHUD=1`。
- **protonfixes 默认关**：只有显式传入 `ProtonFixesAppId` 才设置 `UMU_ID`；当前 `GameLaunchService` 不传该字段，默认不启用。
- **退出码不可依赖**：`proton waitforexitandrun` 运行期间，实际游戏进程由 `/proc` 观测判定，不依赖子进程退出码。

## 2. 当前实现总览

| 文件 | 职责 | 当前状态 |
|---|---|---|
| `src/Starward.Linux/Runtime/ProtonRuntime.cs` | 运行时记录 `ProtonRuntime(Id, DisplayName, Version, RootDirectory, ProtonScriptPath, FilesDirectory, Kind, CustomArguments, IsManaged)`；`IsUsable` 按 runner 类型检查可执行文件/目录；`RunnerKind` 区分 Proton/Wine/Umu/Custom | 已实现，有单测 |
| `src/Starward.Linux/Runtime/ProtonLocator.cs` | 扫描 `compatibilitytools.d`、常见 `steamapps/common` 与托管 `<data>/runtimes`，构造 `ProtonRuntime`，按真实路径去重并按兼容层/名称排序；`Find(id)` 用于按 id 查找 | 已实现，有单测 |
| `src/Starward.Linux/Runtime/FallbackRunnerLocator.cs` | 探测系统 `wine`/`umu-run`，合并 `CustomRunnerStore` 的自定义 runner | 已实现，有单测 |
| `src/Starward.Linux/Runtime/RuntimeLocator.cs` | 合并 Proton 与兜底探测结果，Proton 优先 | 已实现，有单测 |
| `src/Starward.Linux/Runtime/CustomRunnerStore.cs` | 读写 `<data>/runtimes/custom-runners.json`，管理自定义 runner 名称/可执行文件/参数 | 已实现，有单测；已接入运行环境页 |
| `src/Starward.Linux/Runtime/ComponentManager.cs` | DXVK/VKD3D 组件清单、安装、版本启用/删除、前缀 DLL 注入与 `WINEDLLOVERRIDES` | 已实现，有单测；已接入运行环境页 |
| `src/Starward.Linux/Runtime/RunnerInstaller.cs`、`ReleaseDownloader.cs`、`ArchiveExtractor.cs` | GitHub Release 查询/下载、tar 解压与托管 Proton 运行时安装 | 已实现；真实网络下载未端到端（F115，匿名 API 限流） |
| `src/Starward.Linux/Runtime/ProtonSession.cs` | `ProtonLaunchRequest` → `ProtonLaunchPlan`（argv、环境变量、要剔除的变量、工作目录、`WinePrefix`）；按 RunnerKind 构造不同 env | 已实现，有单测 |
| `src/Starward.Linux/Games/GameLaunch.cs` | `GameLaunchService.ResolveRuntime()` 先取显式默认运行时再回退首个可用；`StartAsync` 构造 prefix、env、argv，fallback 时注入组件，做前缀占用预检后拉起并等待游戏进程 | 已接入上游启动调用链 |
| `src/Starward.Linux/Games/GamePrefixName.cs` | 把 `GameBiz` 映射为新 prefix 的可读目录名，与 `GameRegistryKeys` 的 folder 对齐（B 服/国际别名共用对应客户端目录） | 已接入 `GameLauncherService`；不负责旧目录迁移 |
| `src/Starward.Linux/Runtime/ProcessWatcher.cs` | 读 `/proc` 的 `WINEPREFIX` 做进程归属判断；等待游戏 exe 出现、等待进程安静、按前缀枚举进程 | 已实现，有单测与真机验证 |
| `src/Starward.Linux/Games/PrefixProcesses.cs` | 启动前扫描 `/proc/<pid>/environ`，识别同一 prefix 已有的进程 | 已接入 `GameLaunchService` |
| `src/Starward.Linux/Runtime/PrefixMetadata.cs` | `PrefixMetadataStore` 读写 `starward-prefix.json`；`IsRuntimeDrift` 比较记录中的 runner/version | 数据层已实现；`IsRuntimeDrift` 目前没有生产调用方 |
| `src/Starward.Linux/Runtime/RuntimeCatalog.cs` | 只读汇总 runner 列表（`Runtimes()`）与已装 prefix 信息（`Prefixes()`），来源描述区分托管/兜底/自定义 | 数据层已实现，有单测；由 `RuntimeEnvironmentService` 接入运行环境页 |
| `src/Starward.Linux/Runtime/DebugShell.cs` | 找可用终端并构造继承同一 plan 环境的 argv | 已实现，有单测；已接入 `GameLaunchService.StartDebugShell` 与游戏页按钮（F113） |
| `src/Starward.Linux/Games/ExtraProgram.cs` | `ExtraProgramStore` 读写 `extra-programs.json`，记录时机（`AfterGameStart` / `Manual`） | 已实现，有单测；已接入 `GameLaunchService` 与游戏设置「附加程序」页（F112/F118） |
| `src/Starward.Linux/Games/GameConfigIni.cs` | 读 `config.ini`，`SetChannel` 定点替换 `channel` 一行并先备份原文件 | 已实现，有单测；由 `RuntimeChannelSwitch` 接入游戏页（F114） |

## 3. 探测与选择

当前探测目录（按代码实际搜索根）：

- `compatibilitytools.d`：`/usr/share/steam`、`/usr/local/share/steam`、`/usr/share/Steam`、`~/.local/share/Steam`、`~/.steam/steam`、`~/.steam/root` 下的 `compatibilitytools.d`；
- `steamapps/common`：`/usr/share/steam`、`~/.local/share/Steam`、`~/.steam/steam` 下的 `steamapps/common`，以及 `~/Games`（后者只扫描目录名以 `Proton` 开头的子目录）。

排除 `SteamLinuxRuntime*`、含 `_v2-entry-point` 的目录；路径按真实路径去重。版本读 `version` 文件最后一个空白字段，并去掉 `<name>-` 前缀。`RuntimeCatalog.Runtimes()` 把兼容层目录排在 Steam 库/自定义路径之前、按名称降序，并把第一个可用项标为推荐项。`GameLaunchService` 先读取 `AppSettings.DefaultRuntimeId`（显式默认失效时回退），否则取第一个可用 runtime；默认运行时可在运行环境页设置。

**没有独立的 `IRunner` 抽象或 `WineRunner` / `CustomRunner` 类**：三类 runner 统一用 `ProtonRuntime` + `RunnerKind` 表示；兜底由 `FallbackRunnerLocator` 探测，自定义 runner 存 `<data>/runtimes/custom-runners.json`（`CustomRunnerStore`），托管 Proton 存 `<data>/runtimes/<id>`。

## 4. Proton 会话环境与启动

`ProtonSession.Build` 生成的启动计划：

| 变量 | 是否设置 | 值 |
|---|---|---|
| `STEAM_COMPAT_DATA_PATH` | 必设 | `PrefixRoot`（`<data>/prefixes/<GamePrefixName.For(GameBiz)>`，如 `hk4e_cn`） |
| `STEAM_COMPAT_CLIENT_INSTALL_PATH` | 必设 | `ClientInstallPath`（`GameLaunchService` 传 `<data>/steamclient`） |
| `STEAM_COMPAT_INSTALL_PATH` | 必设 | 游戏安装目录 |
| `STEAM_COMPAT_APP_ID` | 仅在 `SteamAppId` 非空时设置 | 调用方传入；`GameLaunchService` 当前不传，故缺省不设 |
| `UMU_ID` | 仅在 `ProtonFixesAppId` 非空时设置 | 启用 protonfixes；当前调用不传，默认关 |
| `MANGOHUD` / `MANGOHUD_CONFIG` | 仅 `EnableMangoHud=true` 时设置 | `GameLaunchService` 传 `Settings.EnableMangoHud && MangoHudProbe.IsAvailable()`，默认关 |
| `PROTON_LOG` / `PROTON_LOG_DIR` | 仅 `EnableProtonLog=true` 时设置 | `GameLaunchService` 传 `Settings.EnableProtonLog`；日志写到 `<prefixRoot>/logs`，默认关 |
| `WINEPREFIX` / `WINEDLLOVERRIDES` / `UMU_USE_STEAM` | 始终从环境剔除 | 由 `ProcessRunner` 按 `EnvironmentToUnset` 删除，避免宿主环境串入 |

- 启动参数：`<runtime>/proton waitforexitandrun <安装目录>/<exe> [参数...]`；工作目录为游戏安装目录。
- `proton waitforexitandrun` 在游戏结束前常驻；`proton run` 会提前返回，当前不用。
- 上游给的是 Windows 口径的参数字符串，`SplitArguments` 只处理「双引号包住空格」，不处理 shell 展开或转义。
- 一律使用 `ProcessStartInfo.ArgumentList` / `ProcessRunner` 传 argv，不拼 shell 字符串，不经过 shell。
- 每游戏包装层（gamescope / gamemoderun / 自定义 argv 前缀）配置在 `<data>/game-wrappers.json`，`WrapperCommandBuilder` 将其包在 Proton 命令外层；找不到包装可执行文件时不启动。附加程序配置在 `<data>/extra-programs.json`，`AfterGameStart` 程序在观测到游戏进程后派生，`Manual` 由游戏设置「附加程序」页同 prefix 环境手动启动；`ExtraProgramLauncher` 使用精确可执行路径白名单。`gamescope`（嵌套窗口「星布谷地」）与 `gamemoderun`（游戏进程含 `LD_PRELOAD=libgamemodeauto.so.0`）及自定义包装均已真机验证（F112/F116）。

## 5. 进程观测、prefix 与元数据

- 进程观测读取 `/proc/<pid>/environ` 里的 `WINEPREFIX`；Proton 导出的值可能带尾斜杠，比较前 `TrimEnd('/')`。
- 新前缀里首先出现的进程通常是 `wineboot.exe`，不是游戏；`GameLaunchService` 用「可执行文件名以游戏 exe 结尾」作为匹配谓词，最多等 90 秒。
- 等待到匹配进程后返回该进程的 `Process` 句柄（供上游游玩时长记录等使用）；没等到时返回 `proton` 进程句柄。
- `PrefixProcesses.Find` 在启动前检查同 prefix 已有进程，识别 `WINEPREFIX`、`STEAM_COMPAT_DATA_PATH`（含其 `/pfx`）与 `STARWARD_WINE_PREFIX`；命中时抛 `PrefixBusyException`，不做静默并发启动。
- 当前 prefix 目录：`<data>/prefixes/<GamePrefixName.For(GameBiz)>/`（如 `<data>/prefixes/hk4e_cn/`），其中 `pfx/` 为 Wine 前缀；`GameLaunchService` 只在启动前创建该目录与 `<data>/steamclient`，`pfx/` 由 Proton 初始化。旧有的商店 ID 前缀目录不迁移。
- 首次启动时前缀尚未初始化，`GameLauncherService.SetGenshinEnableHDR` 捕获 `WinePrefixNotInitializedException` 并跳过本次 HDR 注册表写入（记 info 日志）；前缀由 Proton 建好后，下次启动或保存游戏设置时写入生效。`LinuxRegistry` 对未初始化/半成品前缀写入必须拒绝的约束不变。
- **命名 profile**（`<key>@<profile>`）是多组件组合的目标命名约定（`requirements.md` R7.1）；`GameLaunchService.ResolvePrefixDirectory(gameBiz, profile)` 支持该后缀，但 `StartAsync` 不解析 `@profile`，也没有 profile 选择界面。
- `PrefixMetadata` JSON 字段：`schemaVersion`（默认 1）、`gameId`、`profile`、`runnerId`、`runtimeVersion`、`createdAt`、`lastLaunchedAt`、`components`；文件为 `<prefix>/starward-prefix.json`，`Save` 先写临时文件再原子移动。
- `IsRuntimeDrift` 目前只有实现和单测；**启动前不会校验版本漂移，也不会弹出“重建 / 继续”的选项**（`ui-spec.md` §7 是目标行为）。
- 目录名不带区服（区服不是隔离维度）；这与 `requirements.md` §7 一致。

## 6. 区服切换（运行期）

- 核心动作只有一个：把 `<installDir>/config.ini` 的 `[General]` 下 `channel` 改成目标值（官服 `1` / B 服 `14`）。
- `GameConfigIni.SetChannel` 逐行定位 `channel`，只替换该行并先复制 `<path>.starward-<timestamp>.bak` 备份；保留原编码/BOM、其它行与所有无关字节，不经过 `Configuration.Ini` 往返重写。
- 官服 → B 服缺渠道 SDK 时走 Starward 已有的 B 服客户端安装能力；B 服 → 官服无需清理；切服不动 prefix。
- 已接入游戏页右侧栏的运行期切服按钮（F114）：`RuntimeChannelSwitch` 做前置校验与 `GameConfigIni.SetChannel`，游戏页 `ContentDialog` 二次确认后刷新版本状态；运行中/前缀被占用时拒绝，官服→B 服缺渠道 SDK 时只提示不自动补。2026-12-22 隔离真机验证 7.3.0 官服→B 服，`config.ini` 的 `channel=14`、备份文件与无关键保持，`cps`/`sdk_version` 保留原值。缺口：B 服→官服无 SDK 确认场景未端到端，未自动补渠道 SDK。

## 7. 目标口径与实现状态

| 能力 | 目标 | 当前状态 |
|---|---|---|
| 兜底 runner | 系统 wine、umu-run、自定义 argv 模板，与 Proton 同环境口径 | 已实现（F115）：探测、默认运行时、`ProtonSession` 分支；自定义 runner 经隔离真机增删验证；wine/umu-run 真实拉起未单独验证 |
| 环境管理 | runner 与 DXVK/VKD3D 组件的探测、下载、安装、版本选择、删除，落在 `<data>/runtimes/`、`<data>/components/` | 已实现（F115）：GitHub Release 下载、tar 解压、版本启用/删除、fallback 前缀 DLL 注入；真实下载因匿名 API 限流未端到端 |
| 运行环境页 | runner 列表、默认 runtime、组件源、全局默认值、prefix 只读总览与维护操作 | 已接入（F111/F115）：运行时列表（含兜底/自定义）、默认 runtime、组件源与安装/版本管理、自定义 runner、托管运行时删除、HUD / Proton 日志全局开关、prefix 只读总览与重建/清理、诊断命令；无 protonfixes 开关 |
| 附加程序与包装层 | 游戏进程出现后派生 / 手动同环境启动；gamescope 等 argv 外层 | 已接入（F112/F118）：游戏设置「兼容启动」与「附加程序」两页、每游戏 `game-wrappers.json` / `extra-programs.json`、`GameLaunchService` 应用包装与派生 AfterGameStart 程序、手动同环境启动；自定义包装与 AfterGameStart/手动已真机验证，gamescope/gamemoderun 真机验证见 F116 |
| 调试 shell | 用同一 runner/env/prefix 打开终端（`$TERMINAL` 或 xterm） | 已接入（F113）：游戏页按钮 → `GameLaunchService.StartDebugShell` → 同一 runner/env/prefix 终端，cwd 为游戏目录；隔离真机验证 konsole，其它终端按 argv 构造单测 |
| 版本漂移提示 | 启动前比较 `runnerVersion`，提供“重建 / 继续” | 只有 `IsRuntimeDrift`；未接入启动流程 |
| HUD / protonfixes / 日志开关的 UI | 每游戏/全局配置 | 运行环境页提供全局 MangoHud 与 Proton 日志开关，启动时经 `MangoHudProbe` 门控并传入 `ProtonSession`（F111，未做实际启动观测）；protonfixes 与每游戏覆盖未实现 |
| 游戏启动以外的自更新 | — | 按 `R4.10` 不做；只查 AUR 并提示 |

## 8. 运行时相关实测事实

| # | 事实 |
|---|---|
| F1 | 最小 env 四个变量即可，`proton run` rc=0 |
| F2/F19 | 首建 prefix 266 MB（纯 wine）/ 333 MB（含 protonfixes 组件）；E2E 用例里 328 MB |
| F3/F4 | DXVK/VKD3D 由 Proton 落盘；盘符 `c:` / `z:` 如预期 |
| F8 | `proton` 默认分支 argv = `[wine, "c:\\windows\\system32\\steam.exe"] + sys.argv[2:]`；有 `UMU_ID` 且 `UMU_USE_STEAM != "1"` 才走 `umu.exe` |
| F9/F24 | `proton run` 提前返回、rc 恒 0；`waitforexitandrun` 常驻 |
| F10 | 无 `UMU_ID` 时 protonfixes 只 WARN，对前缀零副作用 |
| F11 | HUD 来自宿主隐式层，dwproton 目录内无 mangohud 文件 |
| F12 | `dwproton-bin` 许可 BSD-2/LGPL-2.1/Zlib/MIT/MPL，Starward 保持 MIT |
| F17/F23 | 真实拉起原神过反作弊：`proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643；冷启动 4–8 s |
| F18 | B 服渠道 SDK 是 CEF 4.1.8，隐私弹窗由 CEF 绘制，EIS/uinput 都打不进该弹窗（`Enter` 亦无效） |
| F25 | 新前缀首个进程是 `wineboot.exe`，判定必须匹配游戏 exe |

> 其它跨领域实测事实（WebView、Wine 注册表、Skia、视频壁纸等）见 `status.md` §5；运行时的功能可用性见 `acceptance-table.md` 第 8/16 行等。
