# Starward Linux 移植 · 项目约定

本文件是本仓库的技术决策集合，随决策变化即时更新。与全局 `~/.dsh/AGENTS.md`（行为纪律）分工：那边管"我怎么干活"，这边管"这个项目怎么做"。

## 移植路线（硬性，2026-12-07 对齐；2026-12-09 修订）

- **唯一路线是「路线 A」**：上游 `src/Starward/**`（23 个功能目录、4 个基类、89 个 XAML；整个 `src/` 共 90 个，另 1 个是 `src/Starward.Compat/Themes/Generic.xaml`）**原样编译**，只改平台缝隙。
- **2026-12-09 用户裁定：取消 head，把上游工程本身改造成 Linux 版本**。`src/Starward/Starward.csproj` 改成 `Uno.Sdk` + 单目标 `net11.0-desktop`，`src/Starward.LinuxApp`（含手写页、探针、`facade/`、`UpstreamSpike.props`）整体删除；`src/Starward.Setup`、`src/Starward.Launcher`、`src/Starward.XamlProbe`、`publish.cs` 一并删除（`src/Starward.Setup.Core` 例外保留：上游 `Features/Update` 依赖它的类型，见「工程结构」）。
- **禁止「路线 B」**：在上游之外手写页面/视图模型来“实现同一个功能”。2026-12-07 已发生过一次（上游应用层 0 文件纳入编译、6 个页面全部手写），这是偏离，不是新方案。
- 判据：**功能是否由上游代码执行**。界面与流程由我们的代码执行、上游文件没参与编译，就不算移植。
- 允许的改动只有：上游文件内的平台实现（2026-12-13 起不再用条件编译，直接就是唯一实现）、`src/Starward.Linux` 的平台实现、SkiaSharp 绘制替换、资源与字体。
- 任何“先用自己的代码顶上”必须逐条登记进 `docs/linux-port/porting-ledger.md` 的例外表（原因 + 证据 + 回退条件），未登记视为缺陷。
- 验收以**上游文件**为单位（`已纳入编译` → `能运行` → `已验收`）；`acceptance-table.md` 只回答功能可用性，完成度只在 `porting-ledger.md`。
- `src/Starward.LinuxApp` 及其中 `Pages/*` 临时验证壳已随 head 一并删除；开发期取证的探针在 `tests/Starward.Tests` 的 `LinuxSmoke` 目录（`Category=LinuxSmoke`），不新增工程。
- 平台分支**无分支**：不考虑 Windows。上游文件里不保留条件编译——22 个文件的 38 处 `#if STARWARD_LINUX` 已于 2026-12-13 全部收敛为唯一实现（`#else` 与指令一并删除），应用工程不再定义 `STARWARD_LINUX` 常量（测试中仅保留字符串守卫）。新增 Linux 行为直接写进上游文件，Windows 分支不写。

## 工程结构（2026-12-13 P3 之后）

- **一个应用工程**：`src/Starward/Starward.csproj`（`Uno.Sdk`、`net11.0-desktop`）。上游源码、资源、入口（`Program.cs` → `LinuxEntryPoint`）都在这里，没有第二个 head。
- **平台层**：`src/Starward.Linux/`（XDG 路径、注册表映射、进程与启动、托盘、绘制替换、编解码原生绑定）。只依赖上游库与系统库，不反向依赖应用工程。
- **缺失控件**：`src/Starward.Compat/`（`ImageEx` 等）。上游 `Scighost.WinUI` 只发 Windows 目标，这里补同名同命名空间的实现。
- **`src/Starward.Setup.Core` 保留**：普通 `net11.0` 类库（非 Windows 专属工程），上游 `Features/Update` 要用它的 `ReleaseClient`/`ReleaseManifest` 等类型，删了编不过。
- **版本特性必须生成**：`Uno.Sdk` 默认关闭 `GenerateAssemblyVersionAttribute` 与 `GenerateAssemblyInformationalVersionAttribute`，上游靠 `AssemblyInformationalVersionAttribute` 取 `AppVersion`（日志、UA、更新检查）。`Starward.csproj` 已显式打开，不要关回去——空版本会让 UA 变成非法的 `Starward.Debug/`，异常在 XAML 加载器里被吞掉、表现为启动挂死（`status.md` F65）。
- **不许再引入**：`EnableUpstreamSpike` 之类的构建开关、head 型验证工程、按 `#if` 分支的 Windows 代码。

## 目标与验收

- 把 Starward（WinUI3，MIT）**完整**移植到 Linux，技术栈 Uno 7 + Skia。
- "完整"的定义：`src/Starward/Features/` 下 **23 个功能目录 + 4 个基类文件**（`PageBase`/`WindowBase`/`ContentDialogBase`/`GameFeatureConfig`）逐项验收通过。不接受"先上线、缺口后补"。
- M0 阶段为了先让外壳跑起来，允许在构建时排除未迁移功能（`<Page Remove>` / `<Compile Remove>`），但那是**构建策略不是交付策略**：验收以全量恢复后的功能面为准。
- 平台确实不提供的能力必须写明，并在验收表里标注：**游戏内 Overlay（网页覆盖层）在 Linux 无等价实现**，gamescope/MangoHud 只是帧率叠加，不等于它；**HDR 直通**由合成器决定。这两项列为"功能缺失 + 替代手段"，不冒充等价。
- 验收底线是**四款组合必须可用**：官服原神、B 服原神、官服绝区零、官服星布谷地（`hyg_cn`，`src/Starward.Core/HoYoPlay/GameId.cs:110`，`ERYDdvf0w8`）。四者同级，不存在“只识别不验收”。
- 上游生态优先于本地私货：`Starward.Core` / `GameInstall` / `Language` 原样引用，不为移植改它们的语义。

## 交付与更新（2026-12-09 用户裁定，口径见 `requirements.md` `R4.9`–`R4.11` 与 §19）

- **只交付 Arch 的 AUR 包**，依赖走系统包；不做 AppImage / Flatpak / Snap。
- **不做应用内自更新**：只查 AUR 版本并提示 `pacman -Syu`。
- **不考虑 Windows**：无 Windows TFM、无 Windows 产物、无 Windows 分支。

## 运行时口径

- **dwproton 第一优先，且是唯一必须保证跑通的运行时**。系统 wine、umu-run、自定义 runner 一律保留为兜底路径，不删、不降级实现。
- **环境管理要有**：runner 与 DXVK/VKD3D 组件的下载、安装、版本选择、删除（参考 AAGL），组件落 `<data>/runtimes/`、`<data>/components/`；发布包不内嵌这些二进制。已实现（F115）：`FallbackRunnerLocator`/`RuntimeLocator`、`CustomRunnerStore`、`RunnerInstaller`、`ReleaseDownloader`、`ArchiveExtractor`、`ComponentManager`；运行环境页提供组件源、安装、版本启用/删除、自定义 runner 与托管运行时删除。
- **umu 不否定**：`umu-run` 保留在可执行白名单里，与其它兜底 runner 同等对待，不单独加"不优先"标记。
- dwproton 路径下 Proton 负责：前缀创建、DXVK/VKD3D 落盘、盘符（`z:`→`/`）、`steam.exe` 启动者。我们只负责：构造 env、拉进程、进程观测、注册表/账号、HUD 透传。
- **HUD 不是 Proton 能力**：`MANGOHUD` / `MANGOHUD_CONFIG` 由我们透传给宿主 MangoHud 的 Vulkan 隐式层，默认关闭。
- **退出码不可依赖**：`proton run` 异步、退出码恒 0、不回传子进程 stdout。一切按进程观测判定（进程出现、消失、窗口、日志），不按返回码。
- protonfixes 只在不满足执行条件时打印 WARN、对前缀零副作用；需要 fix 时通过 `UMU_ID` 显式启用，默认关。

## prefix 模型

- **隔离单元 = 一个游戏**，不是"游戏 × 区服"。区服由游戏自身配置决定，共用客户端与 prefix：**切服的核心就是改 `config.ini` 的 `channel`（官服 1 / B 服 14）一个值**，`cps`/`sub_channel` 等属可选、不承担切服语义。官服转 B 服需补渠道 SDK（走 Starward 已有的 B 服客户端能力）；B 服转官服无需清理。切服不改 prefix、不重装客户端。
- 切服的文件改动**只做定点替换**，不经过 `GameConfigIni`/`Configuration.Ini` 往返重写（会丢空值键如 `downloading_mode=`、会重排键序；`SetGameConfigIniAsync` 属于安装收尾路径）。
- 与 Starward 原有模型分工：`LauncherConfig.Channel/SubChannel` 是"装哪个渠道包"的静态标识，`Region` 只分国服/国际服；运行期改 `channel` 是新增能力，与"安装 B 服客户端"（`hk4e_bilibili` → `T2S0Gz4Dr2`）是两条不同路线，UI 上必须分开表述。
- 命名 `<gameId>`（如 `hk4e_cn`），允许一个游戏建多个命名实例（profile）用于不同组件组合。
- **启动前必须检测同 prefix 是否已有进程组**。同 prefix 已有游戏在跑时，反作弊可能不放行后续启动；此时提示用户或等待，不做静默并发启动。
- 账号快照跟着 prefix 的 `user.reg` 走（`MIHOYOSDK_ADL_PROD_CN_*`、`App_LastUserID_*` 等），整段快照、不逐字段推断。

## 技术取舍

### 契约优先（不是简单的"API 优先于 CLI"）

判据不是 API 还是 CLI，而是**谁为这个接口的兼容性作承诺**：

1. 有规范或契约 → 用 API，禁止 spawn：
   D-Bus（portal / Notifications / StatusNotifierItem）、HTTP API（米哈游、AUR RPC）、freedesktop 规范文件（`.desktop`、`mimeapps.list`）、SQLite、System.Text.Json。
2. 无契约、只能读私有实现细节 → 用有稳定输出的 CLI，或"直读 + CLI 校验"双路径：
   例：`pacman` 的内部库布局是私有格式，优先 `pacman -Q`；wine 注册表格式二十年稳定且我们已实测字节级无损，可直读，但关键写入后用 `wine reg query` 回验。
3. **热路径禁止 spawn**：每帧、每秒级循环里调用外部进程，是这条规则真正要禁止的东西。系统信息走事件/缓存/API。

### fork 即用，PR 顺带（2026-12-20 用户裁定）

- **依赖缺能力就 fork 依赖源码改依赖**，不在应用层绕路：不做假程序集/门面（shim/facade）、不做构建期 IL 改包、不覆盖 `~/.nuget/packages`。fork 范围不限于 Uno（CommunityToolkit、tooling 等同样）。
- **fork 只做通用修复**：不含 Starward 专属逻辑、命名或提交信息；Starward 特有的绕路与配置留在本项目（登记在 `patches.md` 的「平台替代（非依赖补丁）」表）。
- 本地 fork 放在 `/home/qie2035/projects/github/<repo>`（不放 `/tmp`）；补丁的权威形态是 fork 分支上的 commit。
- 依赖消费统一走仓库内 feed：`forks.lock.json` 固定 fork 的 repo/branch/commit 与 GitHub Release 上 `.nupkg` 的 sha256；`tools/forks.sh sync` 同步到 `artifacts/forks-feed`（`build-local` 可从本地 fork 重建）；根 `nuget.config` 用 `globalPackagesFolder=.nuget/packages` + `packageSourceMapping` 消费，包缓存隔离在仓库内。fork 的构建/打包脚本在 fork 仓库（`build/linux-packages.sh`）；产物发布到 GitHub Release，不发布到 nuget.org。
- 上游缺什么，直接 fork 改，本地配置立刻用起来；不提"等上游合并后再做"的路径。提交 PR 顺带。
- 每处 fork / 平台替代必须记进 `patches.md`：改了什么、为什么、如何跟随上游更新。
- 平台替代（无公开源码的依赖如 Scighost.WinUI、Windows 专用 API 如 WinAppSDK Widgets/Pickers、Win2D/ComputeSharp 绘制面、Codec 原生适配）不属于依赖补丁，登记在 `patches.md`「平台替代（非依赖补丁）」表。

### 主线优先级

1. **运行时层**：dwproton 第一优先路径是必须保证跑通的基线；兜底 runner 与环境管理按 `requirements.md` R16.5 排在 dwproton 直连与上游应用层接入之后。
2. **平台缺口**：WebView、Skia/Win2D 绘制面、注册表/窗口/进程等平台缝；依赖缺能力按「fork 即用」规则修依赖，不在应用层绕路。
3. **平台面已有的新界面与接线**：运行环境页、附加程序/包装层、调试 shell、运行期区服切换；当前状态与缺口以 `status.md` / `acceptance-table.md` 为准，不在本文件复述。

### 依赖优先于手搓

能用成熟依赖就不要自己写。已知替换关系：

| Windows 依赖 | Linux 方案 |
|---|---|
| `Microsoft.Graphics.Win2D` / `Starward.Win2D` / `ComputeSharp.D2D1` | Uno 7.0.65 自带的 Win2D 类型全是 `internal`（应用侧拿不到，`status.md` F60）；由 `src/Starward.Linux/Drawing/` 用 SkiaSharp 提供同名 `Canvas*`/`Effect*` 类型与着色器面，上游调用点不改；确实缺的成员再补 |
| `Starward.Codec`（`net10.0-windows7.0`，**纯托管壳**） | **引用原版 dll** + 系统 `libjxl`/`libavif`/`liblcms2`/`libultrahdr` + `DllImportResolver`；Media Foundation 的 VP9 换 ffmpeg。不重写、不搬反编译源码 |
| `Starward.HPatch`（纯托管 hdiff 引擎） | **保留原版**：`Starward.GameInstall` 的分块/整包更新要用 |
| `Starward.GameInput`（封 Windows GameInput） | `Silk.NET.SDL` |
| `Vanara.PInvoke.*` | libc / XDG / portal |
| `H.NotifyIcon.WinUI` | 自建 StatusNotifierItem（已实现，Tmds.DBus） |
| `H.InputSimulator` | `uinput` / `ydotool` |
| `Starward.SharpSevenZip`（netstandard2.0，需 7z 原生库） | 保留，缺库时回退 `SharpCompress` |
| `Starward.Assets`（纯 content） | 直接复用 |

## 界面分层

- 以下为设计口径；运行环境页、附加程序/包装层、调试 shell 与运行期区服切换均已接入 UI（N1/N2 的剩余缺口见验收表），实际接入状态以 [`docs/linux-port/status.md`](docs/linux-port/status.md) 与 [`docs/linux-port/acceptance-table.md`](docs/linux-port/acceptance-table.md) 为准。
- **全局资源**（Runner 探测与列表、组件源、全局默认值、诊断）→ "运行环境"页，位于左侧导航、设置之上。
- **每游戏配置**（用哪个 prefix、区服渠道、HUD 开关、附加程序、启动参数、调试 shell）→ 各游戏自己的设置页，与 Starward 原有设计一致。
- 运行环境页只保留"已安装 prefix 的只读总览 + 维护操作（重建/清理）"，不承载单游戏配置。
- 详细字段与交互见 `docs/linux-port/ui-spec.md`。

## 附加程序

- **包装层**（`gamescope` / `gamemoderun` / 用户脚本）与**附加程序**是两回事：包装层改的是游戏自身的 argv 外层，附加程序是独立进程。
- 附加程序 = 可配置列表，两档时机：
  - `随游戏启动`：**必须在游戏进程出现之后派生**（反作弊校验启动者，抢跑会弄脏链路）。
  - `手动同环境启动`：继承同一 prefix 环境，用户手动触发（如 BetterGI）。

## 本机验证环境（2026-12-22 实测）

- 桌面是 Wayland + XWayland（缩放 1.25）。`xdotool` 在本机无法可靠移动/点击，不要用于真机 UI 验证。
- 真实鼠标输入优先用 `kwin-mcp`（KWin EIS，坐标是逻辑坐标，先 `window_geometry` 读窗口 frame/client）；或用 `ydotool`（uinput，`ydotoold` 已运行）。
- 全屏截图用 `spectacle -b -n -f -o <file>`；`import` 可能报缺文件名，`kwin-mcp screenshot` 对本应用子窗口可能返回纯黑。

## 文件整洁（硬性）

适用于**任何文件**：代码、文档、脚本、配置、夹具。不整洁即缺陷。

- **一份文件一个职责**，并在头部写清「负责什么 / 不负责什么 / 更新时机」。
- **同一事实只存一处**。发现重复立刻合并，不留副本，不留“新旧并存、读者自行判断”。
- **过时内容进 `archive/`**，归档不维护、不作依据；现行文档不得引用归档内容。
- **追加必须保持结构**：不许在文末乱序追加段落破坏既有章节；新内容进对应章节或新建专章。
- **改动后自检**：孤立引用、死链接、过期路径、重复实现、没人调用的函数/字段、遗留的临时文件。
- **命名与位置可预测**：同类文件放同类目录（截图进 `screenshots/`、夹具进 `fixtures/`）；补丁不放文件——它的权威位置是 fork 分支的 commit，只在本仓库留台账行（`patches.md`）。
- 临时产物只放 `/tmp`，用完即清；留在工作区外的产物要么迁回，要么删掉并说明。

## 文档

- 移植文档全部在 `docs/linux-port/`，**入口是 [`README.md`](docs/linux-port/README.md)**：它定义每份文档的职责与阅读顺序，新会话先读它。
- 仓库根 `README.md` 是仓库入口；`docs/` 下的上游说明文档（`README.*.md`、`ThirdParty.md`、`UrlProtocol.md`、`Localization*.md`、`Privacy*.md`）不属于移植文档体系，仅保留上游参考与 Linux 现状说明，状态事实以 `docs/linux-port/` 为准。
- 结构与职责：`requirements.md`（需求与口径，唯一权威）→ `status.md`（当前状态）→ `porting-ledger.md`（上游覆盖率）→ `acceptance-table.md`（功能可用性）→ `runtime.md` / `ui-spec.md` / `patches.md`。`archive/` 只读。
- 文档与代码不一致时**以代码行为为准**，并立刻修文档。
- 外部评测/上游版本信息一律标日期，过期的结论要重测而不是引用。
- 结论必须标证据等级：**本机实测 / 上游源码已读 / 外部转述待验**。外部转述的结论不得写成事实。
- 新事实进 `status.md` 的事实索引，新口径进 `requirements.md`（需用户确认），新缺口进 `status.md` 阻塞表，新补丁进 `patches.md`。
