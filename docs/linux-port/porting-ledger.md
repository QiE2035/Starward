# 移植台账（以上游文件为单位的覆盖率）

> **唯一职责**：回答“上游的哪个目录/基类已经纳入编译、能运行、验收过”，以及“哪些地方用了临时实现、为什么、什么时候能回退”。
> **不负责**：用户功能好不好用（见 [`acceptance-table.md`](acceptance-table.md)）、需求口径（见 [`requirements.md`](requirements.md)）、补丁与平台替代细节（见 [`patches.md`](patches.md)）。
> 更新时机：纳入/替换/撤销一个上游文件或一个临时实现时。

> **状态四档**：`未纳入编译` → `已纳入编译` → `能运行` → `已验收`。**只有本表能写“移植完成”。**
> `acceptance-table.md` 的 `✅` 表示用户当前可用并有证据；本表的 `已验收` 要求该目录的上游文件级验收已经清账（目前只有 RPC 达到这一档，其余目录在 `R16.6` 逐项结清）。两表不一致时，以本表判“移植完成度”、以验收表判“功能可用性”。

---

## 1. 基类（4）

| 上游文件 | 状态 | 说明 |
|---|---|---|
| `src/Starward/Features/PageBase.cs` | 能运行 | 上游应用壳与各功能页的基类，随应用工程编译 |
| `src/Starward/Features/WindowBase.cs` | 能运行 | Linux 窗口实现接在 `Starward.Linux.Platform`（X11 可见性、窗口几何、最小化）；见 `status.md` F82/F91 |
| `src/Starward/Features/ContentDialogBase.cs` | 能运行 | 随上游对话框页面使用 |
| `src/Starward/Features/GameFeatureConfig.cs` | 能运行 | 上游文件保留；Uno 侧镜像表 `src/Starward.Linux/Games/GameFeatureCatalog.cs` 按 `GameBiz` 分派，`GameFeatureCatalogTests` 锁矩阵 |

## 2. 功能目录（23）

| 功能目录 | 状态 | 例外 / 说明 |
|---|---|---|
| Background | 能运行 | 视频壁纸走 mpv render API + 外部 GL 纹理（F93/F96/F98）；图片解码/模糊走平台 Drawing；见 `patches.md` 平台替代表 |
| CloudGame | 能运行 | 只开官方网页版 |
| Codec | 能运行 | 原版 `Starward.Codec` dll + 系统原生库 + resolver（F57）；JXL/AVIF 真图解出；未做 Win2D effect 全量绘制（`acceptance-table.md` 第 3 行） |
| Database | 能运行 | 与上游同 schema；数据库/配置路径走 `LinuxPathService` |
| Gacha | 能运行 | 上游 `GachaLogPage` 等页面已渲染；WebView 类功能见 `acceptance-table.md`；未用新 authkey 端到端 |
| GameAccount | 能运行 | Wine 注册表账号快照；`user.reg` 捕获/切换/恢复字节一致 |
| GameInstall | 能运行 | 上游 `Starward.GameInstall` 栈可编译并跑通下载阶段；2026-12-22 隔离数据完成完整安装、暂停恢复、修复、更新、卸载回归（F110）；真实补丁下载/应用与 hk4e 完整安装未验 |
| GameLauncher | 能运行 | 上游页面；启动走 `GameLaunchService`（dwproton，F17/F23）；2026-12-22 起新前缀使用可读业务名，首启未初始化前缀时跳过 HDR 写入（F105）；安装/更新回归见 F110；运行环境页与组件管理已接入（F111/F115），附加程序/包装层已接入（F112），调试 shell 已接入（F113），运行期区服切换已接入（F114） |
| GamepadControl | 能运行 | `Silk.NET.SDL` + evdev + uinput；虚拟手柄与组合键回放已测，物理键/游戏接受度未全验 |
| GameRecord | 能运行 | 上游页面已渲染；登录/真实角色数据受 B1/B2 冻结影响 |
| GameSelector | 能运行 | 上游 `GameSwitcher`/`MainView` 已渲染；查找已安装游戏对话框路径未验 |
| GameSetting | 能运行 | 上游 `GameLauncherSettingDialog`；过场动画资源管理已打通（F103/F104）；2026-12-22 起「兼容启动」「附加程序」两页承载每游戏包装层与附加程序（F112/F118） |
| Overlay | 已纳入编译 | **平台缺失**：游戏内网页覆盖层无等价实现（gamescope/MangoHud 不是等价物）；验收表标 🚫 |
| Passport | 能运行 | 登录窗口与 XHR 桥修好后可渲染登录页（F107）；真实登录冻结未验（R8.1/R8.5）；平台层保留回调解析 `Passport/HypLoginCallback.cs` |
| PlayTime | 能运行 | 上游服务 + 启动器接入；Linux 以进程生命周期为会话 |
| RPC | 已验收 | Unix domain socket 替代命名管道；预下载 9.78 GB 已真机跑完（F97） |
| Screenshot | 能运行 | portal 采集 + Skia 处理；批转/上传未逐一验收；`LaunchFolderAsync` 已由 P8 实现（F108） |
| SelfQuery | 能运行 | 上游页面已渲染；真实账号数据未验 |
| Setting | 能运行 | 上游九个设置分区已渲染；JSON 配置导入导出未迁 |
| Update | 能运行 | AUR RPC 版本检查 + 提示（R4.10）；不做应用内自更新 |
| UrlProtocol | 已验收 | 平台 `Interop/UrlSchemeRegistration.cs` 解析/注册+单测；`LinuxEntryPoint` 启动注册 XDG `.desktop`/`mimeapps.list` 并刷新 `mimeinfo.cache`，AUR `.desktop` 补两个 scheme 的 `MimeType`（F106）；`UrlSchemeArguments` + `AppInstance_Activated` 接通单实例/冷启动激活，`starward://` 调 `HandleUrlProtocolAsync`、`starward-hyp-login://` 发消息（验收 ✅；HYP 登录窗口已可打开，真实登录回调未验） |
| ViewHost | 能运行 | 上游 `MainWindow`/`MainView` + 平台托盘 SNI/DBusMenu、多窗口；自绘标题栏不再用于过场动画窗口（F104） |
| Widget | 能运行 | 卡片用 Skia 绘制；Windows Widget 宿主/Provider API 属平台缺失，见下方例外表与 `patches.md` |

## 3. 临时实现与平台替代（例外表）

> 下列是**上游在 Linux 上不能原样成立**时由平台层补上的实现。回退条件满足后删除平台实现、恢复上游路径，并在 `patches.md` / `acceptance-table.md` 同步记录。依赖补丁（fork Uno / CommunityToolkit 的提交）不在本表，见 `patches.md`。

| 上游位置 / 能力 | 不能原样使用的原因 | 当前实现 | 回退条件 | 状态 |
|---|---|---|---|---|
| `Features/Passport/HypLoginWindow.xaml(.cs)` | WebKitGTK 无法在保持 URL/Origin 不变的前提下替换响应；Uno 不触发 `DOMContentLoaded`，且 WebView 初始 `Collapsed` 时 `EnsureCoreWebView2Async` 无法完成 | 窗口显示修复（去 Win32 owner/模态；`CenterInScreen` 在 `InitializeWindow`）；XHR 经 P3 脚本消息桥回源，不复刻 WebView2 原生响应替换 | WebKitGTK 补齐能力，或改用原生 HYP 客户端 | 临时（仅登录页；真实登录冻结） |
| `Features/Overlay/*` | Linux 无游戏内网页覆盖层等价能力 | 无 | 平台出现等价能力 | 平台缺失 |
| `Features/Widget/WidgetComServer.cs`、`Microsoft.Windows.Widgets.Providers` | Windows 的 COM Widget 宿主/Provider API 不存在 | `src/Starward.Linux/Widget/WidgetComServer.cs`（`Start()` 返回 false）、`WidgetProvidersShim.cs`（空表/丢弃更新） | Linux 出现桌面小组件宿主 | 平台缺失 |
| `Microsoft.Windows.Storage.Pickers` | WinAppSDK 1.7 文件选择器，Uno 无同命名空间 | `src/Starward.Linux/Storage/Pickers.cs` 转发 Uno `Windows.Storage.Pickers`（GTK/portal；忽略 WindowId） | Uno 提供原生实现 | 临时 |
| `Features/Screenshot/ScrollViewerExtensions.cs` | 直接读 WinRT 私有接口 vtable | `src/Starward.Linux/Screenshot/ScrollViewerExtensions.cs`（恒 false、空转） | 出现受支持的“缩放时忽略滚轮”手段 | 临时 |
| `Features/GameLauncher/GameLauncherPage.xaml`、`Features/GameInstall/PreDownloadButton.xaml` 文字阴影 | `CommunityToolkit.WinUI` 的 `AttachedDropShadow` 在 Uno 7 运行时不可加载 | 2026-12-12 起改为元素级 `ThemeShadow`（`Shadow="{ThemeResource ThemeShadow}" Translation="0,2,8"`）；与上游字形投影观感不同 | CommunityToolkit 提供 Uno 7 可用投影后恢复 | 临时（E1） |
| `Microsoft.Graphics.Canvas.*`、`ComputeSharp.D2D1`（Drawing/Codec/Screenshot/Background/Widget/GameSetting） | Uno 7.0.65 自带 Win2D 类型全是 `internal`（F60）；Win2D/ComputeSharp 为 Windows 专属 | `src/Starward.Linux/Drawing/` 下约 40 个 `Canvas*`/`Effect*` 与 ComputeSharp 着色器面用 SkiaSharp 实现；`src/Starward.Linux/Imaging/` 提供缩略图/图像效果 | Uno 公开可用的 Win2D API，或上游提供跨平台绘制层 | 平台替代（长期方案） |
| `Scighost.WinUI.ImageEx`（`Controls/CachedImage.cs` 等使用） | 该包只发 Windows 目标 | `src/Starward.Compat/ImageEx/ImageEx.cs` 同名控件（测量/比例/解码、Template 重试） | 上游支持 Uno/Linux 或发布跨平台包 | 临时（兼容层） |
| `Starward.Codec` 的原生调用 | 包 TFM 为 Windows，.NET 在 Linux 不按 `.so` 规则探测；`jxl_threads` 还有显式 `NativeLibrary.Load` | `third_party/Starward.Codec/0.5.2/Starward.Codec.dll` + `src/Starward.Linux/Codec/` resolver/UltraHdr 能力检查 + `tools/codec-shims.sh` | 包提供 Linux/跨平台资产或运行时按 Linux 规则解析 | 平台替代 |
| `Features/Background/*` 的 `MediaPlayer` + `CopyFrameToVideoSurface` + `CanvasImageSource` | Uno 未实现该视频帧路径；CPU 拷贝会破坏画质 | `src/Starward.Linux/Video/MpvRenderPlayer.cs` + `MpvVideoSurface.cs`（mpv render API + 外部 GL 纹理） | Uno 实现 GPU→GPU 的 `CopyFrameToVideoSurface` 且能接入 Skia 管线 | 平台替代 |
| `H.NotifyIcon.WinUI`（若上游页面/托盘引用） | Windows 专属托盘库 | `src/Starward.Linux/Tray/`（StatusNotifierItem + DBusMenu，随 `App.EnsureSystemTray` 启动） | 该库支持 Linux/StatusNotifierItem | 平台替代 |
| `Vanara.PInvoke.*`（注册表之外的文件系统/磁盘/显示调用） | Windows P/Invoke | 逐点换 `DriveInfo`/`/sys`/libc/XDG/portal；注册表用 `src/Starward.Linux/Registry/` 同名类型 + MSBuild using 别名 | 上游抽象出平台接口 | 平台替代 |

更细的每项动作与证据在 `patches.md` 的「平台替代（非依赖补丁）」表与 `status.md` §5；依赖缺失能力的修复（乱序列表、WebView X11、X11 标题/层级等）以 fork 分支 commit 为准，见 `patches.md`「本地 fork」表。

## 4. 当前未接入 / 未完成（避免把台账当完成清单）

- Linux 新增界面与接线：运行环境页与组件管理已接入并完成隔离真机验证（F111/F115；F118 完成交互重构，N1 🟡：组件真实下载受 GitHub 匿名 API 限流未端到端）；附加程序/包装层已接入游戏设置的「兼容启动」「附加程序」两页并完成隔离真机验证（F112/F116/F118，N2 ✅，gamescope/gamemoderun/自定义包装均已真机启动）；调试 shell 已接入游戏页（运行中显示 chip）并完成隔离真机验证（F113/F118，N3 ✅）；运行期区服切换已接入游戏页右侧栏 chip 并完成隔离真机验证（F114/F118，N4 ✅）；URL Scheme 生产注册与端到端激活已完成（F106）；`LaunchFolderAsync` 已由 Uno P8 实现（F108）。
- 兜底 runner（wine / umu-run / 自定义）与组件管理：已实现（F115，`FallbackRunnerLocator`/`RuntimeLocator`/`CustomRunnerStore`/`ComponentManager` 等）；真实下载受 GitHub 匿名 API 限流未端到端，口径见 `requirements.md` R6/R16.5。
- 全量验收缺口与待复验项（真实补丁下载/应用、图形/HDR 等）见 `status.md` §0/§3；F94、F99–F101、过场动画更新/热更新、`pd-regress` 已完成；B12 资源窗口关闭崩溃已由 F117 修复，本表在 `R16.6` 清账时更新各目录状态。
