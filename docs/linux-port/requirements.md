# 需求与口径

> **唯一职责**：定义这件事**要做什么、不做什么、做到什么算完成**。所有实现、验收、文档冲突时以本文为准。
> **不负责**：进度（`status.md`）、覆盖率（`porting-ledger.md`）、功能可用性（`acceptance-table.md`）、实现细节（`runtime.md` / `ui-spec.md`）。
> 更新时机：口径变化。**每次变化必须由用户确认**，确认后在此处标记日期，旧口径进 `archive/`。

**当前状态：v2（2026-12-21 整理）。** 除标注 `❓` 的条目外均已由用户确认，构成约束。

标记：`✅` = 口径已在上游 `AGENTS.md` 或既往对话中确认（**不代表实现状态**；实现进度看 `status.md`，功能可用性看 `acceptance-table.md`）；`❓` = 我提出、等你裁定；`⛔` = 明确不做。

---

## 1. 定位

| # | 条目 | 状态 |
|---|---|---|
| R1.1 | 把上游 Starward（WinUI3，MIT）**完整移植**到 Linux，技术栈 Uno 7 + Skia | ✅ |
| R1.2 | “移植”= 功能由**上游代码**执行；不是“用我们的代码实现同样功能” | ✅ |
| R1.3 | 目标用户是本机（CachyOS + NVIDIA + dwproton）先跑通，再谈通用发行版 | ✅（2026-12-07 用户确认） |
| R1.4 | 不追求与上游逐像素一致，但页面结构、交互流程、文案来自上游 | ✅（2026-12-07 用户确认） |
| R1.5 | **不新增功能**：上游没有的功能不在移植中发明；平台缝隙的必要替代必须登记 | ✅（2026-12-07 用户确认） |
| R1.6 | **单实例**：同 `XDG_DATA_HOME` 只允许一个实例，后启的转发参数并退出 | ✅（2026-12-07 用户确认） |
| R1.7 | **离线可启动**：无网络时应用能开、能看本地数据，联网功能按错误降级、不阻塞界面 | ✅（2026-12-07 用户确认） |
| R1.8 | **不收集遥测**：除上游自身接口调用外，不加任何统计上报 | ✅（2026-12-07 用户确认） |

## 2. 完成定义

| # | 条目 | 状态 |
|---|---|---|
| R2.1 | 完成 = `src/Starward/Features/` 的 **23 个功能目录 + 4 个基类**全部“由上游代码执行 + 真机验收通过” | ✅ |
| R2.2 | 平台确实缺失的能力（游戏内 Overlay、HDR 直通）记为“缺失 + 替代手段”，**不冒充等价**，不影响整体完成判定 | ✅ |
| R2.3 | 验收底线是**四款组合必须可用**：官服原神（`hk4e_cn`，`channel=1`）、B 服原神（`hk4e_cn` 且 `channel=14` / 渠道 SDK 齐备）、官服绝区零（`nap_cn`）、官服星布谷地（`hyg_cn`）。四者同级承诺，不设“只识别不验收” | ✅（2026-12-07 用户裁定） |
| R2.3b | 这四款的判定线是**能启动、不崩溃**（即反作弊已通过）；不要求逐款重复测试——用户日常就在用它们。开发阶段真需要复测时按此标准执行 | ✅（2026-12-07 用户裁定） |
| R2.4 | “完成”必须由 `porting-ledger.md` 判定，`acceptance-table.md` 只回答可用性 | ✅ |
| R2.5 | 未纳入编译的功能不得以“我们的页面能用”计入完成度 | ✅ |

## 3. 路线

| # | 条目 | 状态 |
|---|---|---|
| R3.1 | **唯一路线 A**：以**上游工程自身**为应用工程（`src/Starward/Starward.csproj` 改造成 Uno/Skia 目标），23 个功能目录、4 个基类、89 个 XAML（`src/Starward` 内实测，另 `src/Starward.Compat` 有 1 个）与资源原样编译；**不另设 head 工程** | ✅（2026-12-09 用户裁定，取代 2026-12-07「纳入 head 编译」的写法） |
| R3.2 | **禁止路线 B**：在上游之外手写页面/视图模型实现同一功能 | ✅ |
| R3.3 | 允许的改动只有四类：上游文件内的平台缝（直接成为唯一实现，不保留条件编译分支）、`src/Starward.Linux` 平台实现、SkiaSharp 绘制替换、资源与字体 | ✅ |
| R3.4 | 任何“先用自己的代码顶上”必须逐条登记进 `porting-ledger.md` 例外表（原因/证据/回退条件） | ✅ |
| R3.5 | 不设独立验证壳/head 工程：原 `src/Starward.LinuxApp` 已随 `R3.1` 整体删除（含手写页、探针、`facade/`、`UpstreamSpike.props`）；不新增手写页面或视图模型来替代已纳入编译的上游页面，开发期探针迁入 `tests/Starward.Tests`（`Category=LinuxSmoke`） | ✅（2026-12-09 用户裁定） |
| R3.6 | 先证明上游 XAML 能在 Uno/Skia 上编译并运行（**单功能打样**）再规模化；打样目标 `GameSetting`（无 WebView、无 Win2D，覆盖注册表/prefix/绑定三条主链路） | ✅（2026-12-07 用户确认） |
| R3.7 | 平台分支**单向化**：不考虑 Windows（`R4.11`），不维护两套实现；`#if STARWARD_LINUX` 及 `#else` 已全部移除（2026-12-13 完成，实际为 22 个上游文件 38 处，`STARWARD_LINUX` 常量不再定义） | ✅（2026-12-09 用户裁定；2026-12-21 订正数字） |

## 4. 范围

| # | 条目 | 状态 |
|---|---|---|
| R4.1 | 范围 = 上游应用层全量 + 必要的平台层；不含上游不提供的功能（如 Linux 云游戏客户端） | ✅（2026-12-07 用户确认） |
| R4.2 | 云游戏只开官方网页版（Linux 无客户端），`/proc` 探测恒 false 属平台事实 | ✅ |
| R4.3 | 安装/更新/校验/卸载复用上游 `Starward.GameInstall`，不重写 | ✅ |
| R4.4 | `Starward.Core` / `GameInstall` / `Assets` 原样引用，不为移植改其语义；`Starward.Compat` 作为缺失控件的兼容层允许平台实现（如 `ImageEx`），逐项登记在 `patches.md` 的「平台替代（非依赖补丁）」表 | ✅ |
| R4.5 | 仓库与发布产物都**不内嵌** wine / Proton / DXVK 二进制（体积、许可、FHS、与系统包冲突）；这些由 R4.6 的组件管理在运行时下载到用户数据目录 | ✅（2026-12-07 用户确认） |
| R4.6 | 但**应用内必须有环境管理**：runner 与 DXVK/VKD3D 组件的探测、下载、安装、版本选择、删除（参考 AAGL 的组件管理）；组件落在 `<data>/runtimes/`、`<data>/components/` | ✅（2026-12-07 用户裁定） |
| R4.7 | 不做容器封装：不实现 `SteamLinuxRuntime` / pressure-vessel 管理；`umu-run` 用它自带的容器属“调用现成工具” | ✅ |
| R4.8 | 优先级：环境管理记为 TODO，排在「dwproton 直连路径跑通 + 上游应用层接入」之后；**dwproton 第一优先的口径不变** | ✅（2026-12-07 用户裁定） |
| R4.9 | **交付形态只有一种：Arch Linux 的 AUR 包**（`makepkg`/`pacman` 安装与升级）。不做 AppImage / Flatpak / Snap / 自解压安装包 | ✅（2026-12-09 再次确认；与 `acceptance-table.md` 第 20 行一致） |
| R4.10 | **不做应用内自更新**：检查更新只做「查询 AUR 版本并与当前版本比较 + 提示用户用 pacman 升级」，不下载、不替换自身、不打二进制补丁。上游 `Features/Update` 的 Windows 自更新路径缝掉 | ✅（2026-12-09 再次确认） |
| R4.11 | **不考虑 Windows**：不保留 Windows 目标框架、不构建 Windows 产物、不维护 Windows 代码分支（见 `R3.7`）。上游 Windows 专属工程 `src/Starward.Setup`、`src/Starward.Launcher` 与 `publish.cs` 已删除；`src/Starward.Setup.Core` 例外保留，因为上游 `Features/Update` 需要它的 `ReleaseClient` 等类型 | ✅（2026-12-09 用户裁定；2026-12-21 订正 `Setup.Core` 例外） |

## 5. 功能面验收单元

上游 23 个功能目录 + 4 个基类，逐项验收（明细见 `porting-ledger.md`）：

**基类 4 个**：`PageBase`、`WindowBase`、`ContentDialogBase`、`GameFeatureConfig`（均在 `src/Starward/Features/` 根）。

**功能目录 23 个**（`ls src/Starward/Features` 实测）：

| 1 Background | 2 CloudGame | 3 Codec | 4 Database | 5 Gacha |
|---|---|---|---|---|
| **6 GameAccount** | **7 GameInstall** | **8 GameLauncher** | **9 GamepadControl** | **10 GameRecord** |
| **11 GameSelector** | **12 GameSetting** | **13 Overlay** | **14 Passport** | **15 PlayTime** |
| **16 RPC** | **17 Screenshot** | **18 SelfQuery** | **19 Setting** | **20 Update** |
| **21 UrlProtocol** | **22 ViewHost** | **23 Widget** | | |

行数、依赖与逐项目标见 `porting-ledger.md`（权威清单）；本表只用于理解范围。

| # | 条目 | 状态 |
|---|---|---|
| R5.1 | 验收三档：`未纳入编译` → `能运行` → `已验收`（真机行为对齐上游） | ✅ |
| R5.2 | 每个功能必须有真机证据（截图/日志/单测名），无证据不算验收 | ✅ |
| R5.3 | 依赖真账号/真手柄的功能，允许“链路已验证（请求发出、错误码已映射）+ 标注缺账号/缺设备”停在 `能运行`，**不计入 `已验收`**，并在 `porting-ledger.md` 标明卡在哪件设备/账号上 | ✅（按建议落地，2026-12-07） |

## 6. 运行时

| # | 条目 | 状态 |
|---|---|---|
| R6.1 | dwproton 第一优先，且唯一必须跑通；系统 wine / umu / 自定义 runner 保留为兜底 | ✅ |
| R6.2 | `umu-run` 不否定、不加“不优先”标记 | ✅ |
| R6.3 | Proton 负责前缀、DXVK/VKD3D、盘符、`steam.exe` 启动者；我们只管 env/进程/注册表/账号/HUD 透传 | ✅ |
| R6.4 | 退出码不可依赖，按进程观测判定（`/proc`，`WINEPREFIX` 去尾斜杠，先出现的 `wineboot.exe` 不算游戏） | ✅ |
| R6.5 | 启动前检测同 prefix 是否有进程组，不静默并发启动 | ✅ |
| R6.6 | HUD 由宿主 MangoHud 隐式层承担，默认关闭 | ✅ |
| R6.7 | protonfixes 默认关，需要时按游戏显式开 | ✅ |
| R6.8 | 细节规格见 `runtime.md` | ✅ |

## 7. prefix 与切服

| # | 条目 | 状态 |
|---|---|---|
| R7.1 | prefix 隔离单元 = 一个游戏（`prefixes/<gameId>`）；多组件组合用 `@profile` | ✅ |
| R7.2 | 切服 = 只改 `config.ini` 的 `channel` 一行（官 1 / B 14），定点替换，不做往返重写 | ✅ |
| R7.3 | 官→B 缺 SDK 走上游 B 服客户端安装能力；B→官不清理；切服不动 prefix | ✅ |
| R7.4 | 切服与“安装 B 服客户端”是两条路线，UI 上分开表述 | ✅ |
| R7.5 | 账号快照跟着 `user.reg` 整段走（`MIHOYOSDK_ADL_PROD_CN_*`、`App_LastUserID_*`），不逐字段推断；B 服键名带渠道段 `_CN_14_0_` | ✅ |

## 8. 账号与登录（冻结）

| # | 条目 | 状态 |
|---|---|---|
| R8.1 | 账号登录（HYP / 网页登录）、战绩、抽卡链接刷新、第三方登录 **全部冻结** | ✅ |
| R8.2 | 冻结原因：WebKitGTK 无法在不改 URL 的前提下替换响应，登录页只能本地供给 → 跨源调 API 失败 | ✅ |
| R8.3 | 冻结期间不写替代实现（不手写登录页、不做 Cookie 手贴流程） | ✅ |
| R8.4 | 上游 issue 正文保留，等提交 | ✅ |
| R8.5 | 本移植**暂不做登录相关功能**（2026-12-07 用户裁定）；解冻只认两条：① 上游修复或平台出现等价能力；② 用户再次明确批准走 C# 原生 `hyp-connect` 登录（记为 TODO，需重新批准才动） | ✅（2026-12-07 用户裁定） |
| R8.6 | 冻结不影响未登录即可用的功能（抽卡本地记录、安装、设置、托盘、手柄等） | ✅ |

## 9. 附加程序与包装层

| # | 条目 | 状态 |
|---|---|---|
| R9.1 | 包装层（gamescope / gamemoderun / 脚本）与附加程序是两回事 | ✅ |
| R9.2 | 附加程序两档时机：随游戏启动（必须在游戏进程出现后派生）、手动同环境启动 | ✅ |
| R9.3 | 调试 shell 与同环境辅助程序共用同一套 env 构造 | ✅ |

## 10. 界面

| # | 条目 | 状态 |
|---|---|---|
| R10.1 | “运行环境”页承载全局资源（runner 探测/组件源/全局默认/诊断），位于导航、设置之上 | ✅ |
| R10.2 | 每游戏配置在该游戏自己的页面/设置里，与上游设计一致 | ✅ |
| R10.3 | 运行环境页只保留 prefix 只读总览 + 维护操作（重建/清理） | ✅ |
| R10.4 | 页面结构、交互、文案以上游 XAML 为准；`ui-spec.md` 只补 Linux 特有部分 | ✅（按建议落地） |
| R10.5 | 视觉沿用上游资源（Fluent/Material），不引入自研设计系统 | ✅（按建议落地） |

> R10 是界面口径，不代表已落地；当前缺的页与接线见 `acceptance-table.md` 的「Linux 新增界面与接线」与 `status.md`。

## 11. 技术依赖替换

| # | 上游依赖 | Linux 方案 | 状态 |
|---|---|---|---|
| R11.1 | `Microsoft.Graphics.Win2D` / `Starward.Win2D` / `ComputeSharp.D2D1` | Uno 7.0.65 自带的 Win2D 类型全是 `internal`（应用侧不可用，见 `status.md` F60）；由 `src/Starward.Linux/Drawing/` 在 `Microsoft.Graphics.Canvas` 命名空间提供约 40 个 `Canvas*`/`Effect*` 类型与 ComputeSharp 着色器面的 SkiaSharp 实现，上游调用点不改 | ✅（2026-12-21 订正：以实测 F60 为准） |
| R11.2 | `Starward.Codec`（`net10.0-windows7.0`，**纯托管壳**） | **引用原版 dll**（`ExcludeAssets="all"` + 直指 `lib/net10.0-windows7.0/`）+ 系统原生库（`libjxl`/`libavif`/`liblcms2`/`libultrahdr`）+ `DllImportResolver`；Media Foundation 的 VP9 路径换 ffmpeg。**不重写、不反编译**，删 `src/Starward.Linux.Codec` | ✅（2026-12-09 更正，证据 `status.md` F57） |
| R11.3 | `Starward.GameInput` | `Silk.NET.SDL` | ✅ |
| R11.4 | `Vanara.PInvoke.*` | libc / XDG / portal | ✅ |
| R11.5 | `H.NotifyIcon.WinUI` | 自建 StatusNotifierItem（Tmds.DBus.Protocol） | ✅ |
| R11.6 | `H.InputSimulator` | uinput / ydotool | ✅ |
| R11.7 | `Starward.SharpSevenZip` | 保留，缺原生库时回退 `SharpCompress` | ✅（按建议落地） |
| R11.8 | `Starward.Assets`（纯 content） | 直接复用 | ✅ |

### 11.1 依赖处理口径

| # | 口径 | 状态 |
|---|---|---|
| R11.9 | 能用成熟依赖就不手搓；手搓必须写明理由与回退 | ✅ |
| R11.10 | 上游依赖缺能力 → **fork 依赖源码改依赖**（fork 只做通用修复，不含 Starward 专属逻辑/命名，范围不限 Uno）；补丁的权威形态是 fork 仓库分支上的 commit，PR 顺带；每处补丁记 `patches.md`。fork 产物经 GitHub Release 发布 `.nupkg`，由 `forks.lock.json` 固定 commit/URL/sha256，`tools/forks.sh sync` 取到仓库内 `artifacts/forks-feed`，根 `nuget.config` 用仓库内包缓存（`.nuget/packages`）+ `packageSourceMapping` 消费；**禁止**覆盖 `~/.nuget/packages`、手写假程序集/门面（shim/facade）与构建期 IL 改包 | ✅（2026-12-20 用户裁定，取代 2026-12-13 口径） |
| R11.11 | `Starward.HPatch` **保留原版**（纯托管 hdiff 补丁引擎）：`Starward.GameInstall` 的分块/整包更新要用（`ChunkUpdateStep`、`PackageUpdateStep`），与自更新无关 | ✅（2026-12-09 更正“零引用”的误判） |
| R11.12 | 无源码的依赖只允许两种处置：**引用原版**（能跑就不碰），或**一个职责单一的薄适配库**（仓库内，头部写清对应关系）；禁止把反编译源码成批搬进仓库。已登记的薄适配库/平台替代见 `patches.md`「平台替代（非依赖补丁）」表 | ✅（2026-12-09 用户裁定，2026-12-20 补登记表） |
| R11.13 | 视频壁纸的**画质口径与上游一致**：分辨率取 `PlaybackSession.NaturalVideoWidth/Height`、帧率跟随源（上游 `MediaPlayer` + `CopyFrameToVideoSurface` + `CanvasImageSource` 就是原尺寸原帧率，没有任何降采样或节流）。**不允许用降分辨率、降帧率、降色深换 CPU**；优化只能落在拷贝链、帧调度、纹理复用、GPU 路径上。旧链路的 `MaxFrameEdge = 1280` 降级已于 2026-12-14 随 mpv render API 上线从壁纸路径移除（常量仅剩缩略图用途），纹理按元素设备像素尺寸建、帧率跟随源 | ✅（2026-12-15 真机：原尺寸纹理、帧率跟随源、单核 23–27%；F96 花屏已修复，见 `status.md` F96） |

## 12. 构建与项目结构

| # | 条目 | 状态 |
|---|---|---|
| R12.1 | 解决方案 `Starward.slnx`；Uno 版本由 `global.json` 固定 | ✅ |
| R12.2 | **工程结构（当前形态）**：`src/Starward`（唯一应用工程，`Uno.Sdk`，单目标框架 `net11.0-desktop`）+ `src/Starward.Linux`（平台层）+ `src/Starward.Core` / `src/Starward.GameInstall` / `src/Starward.Language` / `src/Starward.Compat`（库；`Compat` 见 `R4.4`）+ `src/Starward.Setup.Core`（`R4.11` 的保留例外）。**不设 head 工程** | ✅（2026-12-09 用户裁定，取代 2026-12-07 的“head + 上游原样引用”） |
| R12.3 | 构建期排除（`<Page Remove>` / `<Compile Remove>`）只允许作为**过程中**手段，必须逐项登记替换计划；交付前清零 | ✅ |
| R12.4 | `UnoFeatures` 按需最小化（`Skia;Toolkit;WebView;MediaPlayerElement`），扩一项记一条台账 | ✅ |
| R12.5 | 构建产物、临时产物不入库 | ✅ |
| R12.6 | **仓库里不留只服务于开发期取证的东西**：探针迁进 `tests/Starward.Tests` 的门控集成测试（`Category=LinuxSmoke`），不为探针新增工程；临时诊断日志随修随删 | ✅（2026-12-09 用户裁定） |
| R12.7 | 环境变量只允许三类：① 用户可配置（`STARWARD_CONFIG_DIR`、`STARWARD_LOG_LEVEL`）；② 测试门控（`STARWARD_LIVE`/`STARWARD_E2E`/`STARWARD_GAMEPAD`）；③ 诊断开关统一收在一个文件里。其余一律进配置文件 | ✅（2026-12-09 用户裁定） |
| R12.8 | 打包脚本放 `packaging/aur/`（`starward`、`starward-git`、`starward-bin` 三种 PKGBUILD 等），替代 Windows 的 `publish.cs` | ✅（2026-12-09；2026-12-22 改为三变体） |

## 13. 质量门槛

| # | 条目 | 状态 |
|---|---|---|
| R13.1 | 单测用 xunit；涉及数据库的用例挂 `[Collection("database")]` | ✅ |
| R13.2 | 需要真机/真网络/真设备的用例用环境变量门控（`STARWARD_LIVE` / `STARWARD_E2E` / `STARWARD_GAMEPAD` 等），默认跳过 | ✅ |
| R13.3 | 每次提交前全量测试必须绿（2026-12-21 实测 361 例通过） | ✅ |
| R13.4 | 提交粒度：一个可验证的成果一提交，提交信息说清“做了什么/为什么” | ✅ |
| R13.5 | 改动既有文件前先看它原有 API（`git show HEAD:<path>`），不整体覆写 | ✅ |

## 14. 证据与文档

| # | 条目 | 状态 |
|---|---|---|
| R14.1 | 结论必须标证据等级：**本机实测 / 上游源码已读 / 外部转述待验** | ✅ |
| R14.2 | 外部结论（评测、版本、社区说法）必须带日期，过期重测 | ✅ |
| R14.3 | 文档与代码冲突时以代码行为为准，并立刻改文档 | ✅ |
| R14.4 | 一份文件一个职责，头部写“负责/不负责/更新时机”；同一事实只存一处 | ✅ |
| R14.5 | 过时内容进 `archive/`，归档不维护、不作依据 | ✅ |
| R14.6 | 追加内容必须保持既有结构，不许在文末乱序追加 | ✅ |
| R14.7 | 任何文件（代码/文档/脚本）增删改后检查孤立引用、死链、重复实现 | ✅ |
| R14.8 | 以上整洁原则同时写入项目 `AGENTS.md` 与全局 `~/.dsh/AGENTS.md` | ✅ |

## 15. 工作方式

| # | 条目 | 状态 |
|---|---|---|
| R15.1 | 只读请求（看看/调研/你觉得呢）只汇报，不写文件、不提交、不建时间线 | ✅ |
| R15.2 | 动手只认明确措辞（改/写/实现/提交/跑/修/继续推进） | ✅ |
| R15.3 | 方案讨论、纠错、澄清不等于执行指令 | ✅ |
| R15.4 | 一次只问一个问题；拿不准先问，不“顺手做了” | ✅ |
| R15.5 | 不擅自改口径、不擅自扩大范围 | ✅ |
| R15.6 | 每次实质推进后同步 `status.md`；新事实当场落文档 | ✅ |

## 16. 里程碑顺序

| # | 阶段 | 内容 | 状态 |
|---|---|---|---|
| R16.1 | M0 | 外壳、单实例、托盘、WebView 闸门、运行时探测 | ✅ 完成（2026-12-07） |
| R16.2 | M1 | dwproton 真实拉起游戏通过反作弊 | ✅ 完成（2026-12-08） |
| R16.3 | M2 | 上游应用层跑起来：单功能打样（`GameSetting`）→ 规模化接入 | ✅ 完成（2026-12-08 全量纳入编译；2026-12-21 实测 `src/Starward` 275 个 `.cs` + 89 个 `.xaml`；2026-12-09 起应用工程即上游工程，见 `R3.1`） |
| R16.4 | M3 | Skia 面到位（Win2D 兼容层 + 绘制替换 + 窗口/显示 API 补齐） | 🟡 主要完成：编译面已过，`Matrix5x4Factory` 已于 2026-12-12 迁入 `src/Starward.Linux/Drawing/`（F59）；剩余运行期逐目录验收在 P4 推进 |
| R16.5 | M4 | **环境管理（runner 与 DXVK 组件的下载/安装/版本/删除）**、兜底 runner、修复、语音包等收尾 | ✅ 环境管理与兜底 runner 已实现（2026-12-22，F115，提交 `90a078e`）；真实网络下载受 GitHub 匿名 API 限流未端到端；修复与语音包按原范围收尾 |
| R16.6 | M5 | 全量验收、缺口清账、文档定稿 | ⬜ 未开始 |
| R16.7 | M6 | **结构收口**：单工程化（head/Setup/Launcher 已删，`Setup.Core` 按 `R4.11` 保留）、依赖归位、环境变量收口、Arch 三变体打包 | 🟡 进行中（2026-12-09 启动；head/Windows 专属工程与 fork feed 已完成；2026-12-22 `starward` / `starward-git` / `starward-bin` 本地 `makepkg` 均通过；环境变量收口待完成） |

## 17. 冻结 / 挂起

| 项 | 状态 | 解冻条件 |
|---|---|---|
| 账号登录、战绩、抽卡刷新、第三方登录 | 冻结 | R8.5 |
| 游戏内 Overlay | 缺失（无等价实现） | 平台出现等价能力 |
| HDR 直通 | 由合成器决定 | 同上 |
| `rt-fallback`（兜底 runner + 组件管理） | 已实现（2026-12-22，F115） | 不适用 |
| 多显示器 / 分数缩放 / 全局快捷键 | 未处理 | 按需 |
| 应用内自更新 | ⛔ 不做（交 pacman） | 不设解冻条件（`R4.10`） |
| Windows 目标与产物 | ⛔ 不做 | 不设解冻条件（`R4.11`） |

## 18. 问题裁定记录

本节记**裁定结果**：每条只记一次「结论 ← 裁定日期」，之后不再重复提问；没有新条目时视为无待裁定项。

| # | 问题 | 结论（裁定日期） |
|---|---|---|
| Q1 | 目标用户是否只承诺本机环境 | 先本机（CachyOS + NVIDIA + dwproton），通用化后续（2026-12-07） |
| Q2 | 打样功能选哪个 | `GameSetting`（2026-12-07） |
| Q3 | 缺账号/缺设备能否停在「能运行」 | 允许，台账写明缺什么（2026-12-07） |
| Q4 | 是否批准 C# 原生登录 | 暂不，登录冻结（2026-12-07） |
| Q5 | 7z 是否保留 `SharpSevenZip` | 保留 + 缺库回退（2026-12-07） |
| Q6 | 是否允许构建期排除 | 允许但必须登记替换计划（2026-12-07） |
| Q7 | `UnoFeatures` 是否按需扩 | 允许，扩了记台账（2026-12-07） |
| Q8 | 界面是否严格照上游 | 严格照，Linux 差异单列（2026-12-07） |
| Q9 | 交付与更新形态 | **只做 AUR；不做自更新；不考虑 Windows**（2026-12-09，落为 `R4.9`–`R4.11`/§19） |
| Q10 | 是否取消 head、直接改造上游工程 | **取消 head**，上游工程即应用工程（2026-12-09，落为 `R3.1`/`R12.2`） |
| Q11 | 无源码依赖怎么处理 | 引用原版或薄适配库，禁止成批搬反编译源码（2026-12-09，落为 `R11.12`） |
| Q12 | 依赖有问题怎么办、fork 范围与引入方式 | **依赖缺能力就 fork 依赖源码改依赖**：fork 只做通用修复，Starward 专属部分留在本项目，fork 不限于 Uno；fork 产物走 GitHub Release，本仓库用 `forks.lock.json` + 仓库内 feed（`tools/forks.sh` / `nuget.config`）消费，包缓存隔离在仓库内；不做 shim/facade/IL 改包，不覆盖 `~/.nuget/packages`（2026-12-20，落为 `R11.10`） |

**当前没有待裁定项。** 后续若出现，加在本表末尾并把结论回填到对应条目。

## 19. 交付与更新

| # | 条目 | 状态 |
|---|---|---|
| R19.1 | 交付物 = Arch 包（`packaging/aur/` 下 `starward` / `starward-git` / `starward-bin` 三种 PKGBUILD）；当前在仓库内准备并做本地 `makepkg` 验证，不发布 AUR；`.SRCINFO` 由发布时 `makepkg --printsrcinfo` 生成，不在仓库内维护；依赖全部走系统包（含 `libjxl`/`libavif`/`libultrahdr`/`liblcms2`），均含 `mpv` | ✅（2026-12-09；2026-12-21 订正 `.SRCINFO` 维护方式；2026-12-22 改为三变体本地准备） |
| R19.2 | 升级 = `pacman -Syu`。应用内只展示「当前版本 / AUR 最新版本 / 升级命令」，不执行升级 | ✅（2026-12-09） |
| R19.3 | 应用数据固定在 XDG 目录：配置 `$XDG_CONFIG_HOME/Starward`、数据 `$XDG_DATA_HOME/Starward`、缓存 `$XDG_CACHE_HOME/Starward`；不写 `/opt`，不写工作目录 | ✅（2026-12-09） |
| R19.4 | 卸载 = `pacman -R`；用户数据不自动删除（与发行版惯例一致），应用内提供「清理数据目录」入口 | ✅（2026-12-09） |
| R19.5 | 版本号跟随上游 tag；本地打包修订用 `pkgrel` 表达，不改上游版本语义 | ✅（2026-12-09） |
