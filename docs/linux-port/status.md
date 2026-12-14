# 当前状态

> **唯一职责**：回答“现在是什么状态、什么能用、卡在哪、下一步做什么”。
> **不负责**：需求口径（见 `requirements.md`）、覆盖率（见 `porting-ledger.md`）、功能可用性（见 `acceptance-table.md`）、历史（见 `archive/`）。
> 更新时机：每次实质推进、每次阻塞或解阻之后。只写“现在”，历史进 `archive/changelog.md`。

最后更新：2026-12-14。

---

## 0. 进行中（开工前先看这一节）

| 项 | 值 |
|---|---|
| 任务 | 视频壁纸零拷贝已上屏，正在收尾：失败回退、性能 A/B、合回主分支 |
| 分支 | `feat/mpv-surface`（`82d6f2e` 上屏、`3aa2994` 文档）；主分支 `feat/linux-uno` |
| 状态 | mpv → 外部 GL 纹理 → Skia 已真机可见并持续播放（F93）；切游戏、改窗口大小都不破 |
| 未收口 | `build-fallback`（mpv 不可用时回退静图，代码路径已在，未做失败注入验证）、`measure-merge`（合回 `feat/linux-uno`） |
| 已知缺陷 | F94 的卡片行空白只是部分修复（冷启动后仍会空白，点渠道 tab 恢复）；F95 冷启动 / 切游戏后的头几秒只有页面底色 |
| 下一步 | 合分支 → 补 F94/F95 → 用 mpv 不可用场景验回退 |

> 规矩：不要用 `git stash` 承载未完成工作。状态放这里，代码放分支，两者都要能被下一个人（或下一个会话）直接看到。

---|---|
| 任务 | 视频壁纸零拷贝：mpv 渲染到 FBO，把纹理直接交给 Skia，替掉现在的 `libvlc → byte[] → WriteableBitmap → 上传` 全 CPU 路径 |
| 分支 | `feat/mpv-surface`，WIP 提交 `87936ab`（未上屏验证，只到能编译的阶段） |
| 主分支 | `feat/linux-uno`，HEAD `6319d96`；悬停背景的 F73 已在 07:49 由 `3aaf8b2` 修完，**不是待办** |
| 卡点 | fork 侧 P33（`SKCanvasElement.RenderContext`）在工作区改完但**未提交**：`SKCanvasElement.cs`、`SKCanvasVisual.cs`、`SkiaDrawingFactory.cs` 三处修改加新增 `IGraphicsContextProvider.cs`；`MpvVideoSurface` 没在真机上跑过 |
| 下一步 | 先让 fork 补丁编译通过 → surface 上屏 → 连拍两帧量 `compare -metric AE` → 再谈 CPU 降幅 |

> 规矩：不要用 `git stash` 承载未完成工作。状态放这里，代码放分支，两者都要能被下一个人（或下一个会话）直接看到。

---

## 1. 分支与构建

> **2026-12-13（P3）**：head 已删除，`src/Starward.LinuxApp/` 与 `STARWARD_PROBE*` 环境变量不再存在；下文出现的这些名字都是当时的取证记录。运行方式见 §2 第一行。

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno` |
| 解决方案 | `Starward.slnx` |
| Uno | `Uno.Sdk 7.0.22`（`global.json`）/ 运行时包 `Uno.WinUI 7.0.65` |
| 应用工程 | `src/Starward/Starward.csproj`，`Sdk=Uno.Sdk`、单目标 `net11.0-desktop`、`UnoFeatures=Skia;Toolkit;WebView;MediaPlayerElement`；入口是上游 `src/Starward/Program.cs` |
| 应用层状态 | 上游工程**就是**应用：`src/Starward/**`（274 `.cs` + 88 `.xaml`）编译进唯一可执行文件，head、`Setup`、`Setup.Core` 之外的 Windows 专属工程、`Launcher`、`XamlProbe`、`publish.cs` 已删（P3，2026-12-13）。`Starward.Setup.Core` 保留：上游 `Features/Update` 要用它的 `ReleaseClient` 等类型 |

## 2. 已经能跑的东西

| 能力 | 证据 |
|---|---|
| 上游 `MainWindow`/`MainView` 就是应用窗口（P3 之后 `dotnet run --project src/Starward` 直接起它） | 2026-12-13 真机：窗口 `1500x845`（1200×676 DIP @1.25），横幅、五个游戏 tile、底部渠道栏、深色提示卡齐全，`screenshots/p3-upstream-app.png` |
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
| 上游窗口按 `WindowBase.CenterInScreen` 的尺寸摆放 | `AppWindow.MoveAndResize` 在 Skia 下原本是空操作（fork `3ece144e`，`patches.md` P30）；补后实测 `actual=1200x676 scale=1.25 appWindow=1500x845`，kwin 读到 `client 1200x676`（F53） |
| 游戏卡片缩略图 | `sc:CachedImage` 在只给 `Width` 的模板里量到 `120x0` 而不显示；本地 `ImageEx` 改 `MeasureOverride`（父级约束优先、位图比例兜底）+ `OnApplyTemplate` 重试后为 `120x120`，`UniformToFill` 正常裁切（F54） |
| Acrylic 模糊 | Skia 侧走 `AcrylicMaterialBrush` → `SkiaDrawingSession.DrawEffectBackdrop`，棋盘 A/B 左模糊右锐利（F55） |

## 3. 卡住的地方

| # | 阻塞 | 影响 | 现状 |
|---|---|---|---|
| B1 | **WebKitGTK 无法在“不改 URL”的前提下替换响应** | 米哈游登录页只能本地供给，origin 变成回环 → 跨源调 API 失败（`Network Error`）；公告页这类整站反代不受影响 | 已定性为平台能力缺口；上游 issue 草稿在 [`issues/webkitgtk-resource-replacement.md`](issues/webkitgtk-resource-replacement.md)，待提交。登录类功能全部冻结 |
| B2 | 登录/战绩/抽卡刷新需要真账号 | 8 类功能只能验到“请求链路通、错误映射对” | 冻结，等用户提供账号或明确替代路径 |
| B3 | Skia 绘制面只完成编译验证 | Win2D 面目前由 `src/Starward.LinuxApp/Drawing/` 的兼容层顶上（编译 0 错误），但该目录**反向依赖 head**：上游 `Features/Codec/HDR10GammaEffect.cs`、`Features/Screenshot/ImageViewWindow2.xaml.cs` 直接 `using Starward.Linux.Drawing`，**2026-12-12 已迁**到 `src/Starward.Linux/Drawing/`（F59），head 反向依赖已断。运行期只验过设置页一条链路 | `M3`/`M6`：先迁目录，再逐目录真机验收 |
| B4 | 上游应用层已全部纳入编译；真机跑到「能运行」的只有 `GameSetting`（读 + 写，§3.4）、`ViewHost`（外壳，§3.5）、`GameLauncher`（启动链路，`porting-ledger` §2.9）与 `GameInstall`（选址对话框，§2.8 第六个缝） | 其余目录按 `R3.1` 口径**都还不算移植完成**；17 个功能页只验到 XAML 实例化与首次布局（`porting-ledger` §2.10），不证明数据面 | 编译 0 错误（§3.1）；按 §4 顺序逐目录推进 |
| B5 | `hyg_cn`（官服星布谷地）从未在 dwproton 下拉起过 | 四款验收底线之一，未验证即无法结案 | 本机有 `~/Games/hyg_cn` 1.0.0（官方形状 `config.ini`），上游 `GameId.hyg_cn = ERYDdvf0w8`、数据库表映射齐全，只差真机跑一次 |
| B6 | X11 WebView provider 只拦截**顶层导航**（`porting-ledger` §2.12） | 依赖 `fetch("https://starward.local/…")` 做宿主握手的页面（过场动画、更新日志）永远停在「无法连接 Starward」 | 按裁决冻结：WebView 全线暂不推进；补法方向记在 §2.12 |
| B7 | ~~工程结构未收口~~ | 与 `R3.1`/`R4.11`/`R11.10`/`R12.2` 冲突；也是「同一件事两套实现」的来源 | **已解决（2026-12-13，P3）**：head 与 Windows 专属工程、`publish.cs` 已删；22 个上游文件的 38 处 `#if STARWARD_LINUX` 全部收敛为单向（269 行条件编译指令移除，`STARWARD_LINUX` 常量不再需要）；`MergeUpstreamResources()` 随 head 消失。遗留项已于 2026-12-13 清掉：`docs/linux-port/uno-patches/` 已删除 |
| B8 | **`App.Exit` 之后进程在原生卸载阶段 abort**（`vkDestroyDevice`，NVIDIA 620.85.02） | 退出码 134，崩溃报告/核心转储里看不到「正常退出」；旧实现的 `Environment.Exit(0)` 把这个问题掩盖成正常 | 已定性归档 F84（含 gdb 栈与复现步骤），属 Uno X11/Vulkan 卸载路径或驱动，不在「移植改写上游语义」范围内，未修 |

## 3.1 2026-12-08 实测：全量纳入编译已通过

`-p:EnableUpstreamSpike=true`（`src/Starward.LinuxApp/UpstreamSpike.props` 把上游 274 个 `.cs` + 88 个 `.xaml` 链进 Uno head）现在是 **0 错误**。起点是 846 行 / 423 条去重，十七轮下来逐类消掉：Win2D 绘制面（`src/Starward.LinuxApp/Drawing/`，SkiaSharp 实现）、`Starward.Codec`（重写为 Linux 原生绑定）、ComputeSharp/HLSL 向量语义、XAML 侧的 CommunityToolkit 行为与模板控件、以及四处依赖缺陷（P11 `{x:Null}`、P12 字面量转义、P13 `Matrix5x4` 可见性、P18 负数字面量）。

**这只证明编译通过**，不证明能运行：截图/HDR 采样、托盘、小组件宿主三类在运行期由 Linux 侧实现承担，见 `porting-ledger.md` 第 17 轮小节。下一步是把页面真正跑起来（`spike-run`）。

> 2026-12-09：上面的 `EnableUpstreamSpike` 编译入口是**当时的 head 方案**，随 `R3.1` 落地会被删除（上游工程自己成为应用工程）；本节保留为 2026-12-08 的实测记录，不代表当前工程结构，见 `status.md` §3 阻塞表 `B7`。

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

## 4. 下一步（按顺序）

按 `requirements.md` `R16.7`（M6 结构收口）推进，顺序固定；每步做完更新本文与 `porting-ledger.md`，再进下一步。

| 步 | 内容 | 验收 | 状态 |
|---|---|---|---|
| P0 | **文档对齐**（2026-12-09）：把本轮裁定写进权威文档——`requirements.md` 增 `R3.7`/`R4.9`–`R4.11`/`R11.10`–`R11.12`、重写 `R12`、补 `R16.7`、冻结表三行、§18 改为裁定记录、新增 §19 交付与更新；`porting-ledger.md` 增 §2.13（平台层 18 目录三分类）与 §2.14（head 提供的类型）；`patches.md` 增补丁权威形态三分类；`acceptance-table.md` 第 14/20 行回归冻结口径；`README.md` 与根 `AGENTS.md` 同步 | `grep` 无「纳入 head」「未决问题」「双目标」残留；markdown 断链 0 | ✅ 完成（2026-12-09） |
| P1 | **最小可见修复**：① 应用按上游 `RequestedTheme=Dark`；② 上游 `App.xaml` 的 `ThemeDictionaries`（含强调色 `#CBAD8E`）与 `MergedDictionaries`（`CompactCheckBoxStyle`）真正进入应用资源；③ `src/Starward.Compat/ImageEx/ImageEx.cs` 改 `MeasureOverride`（父级高度优先，比例只兜底）恢复 120×120 裁切；④ 恢复两处装饰阴影或改 `ThemeShadow` 并记账；⑤ `Matrix5x4Factory`/`EffectColorMatrix` 迁 `src/Starward.Linux/Drawing/` | 真机截图：提示卡深色、选中框 `#CBAD8E`（取色）、tile 120×120 裁切、卡片有投影；`dotnet test` 绿 | ✅ 五项完成（2026-12-12，见 `F61`/`F54`；④ 为元素级 `ThemeShadow` 补偿，资产见 `screenshots/`） |
| P2 | **依赖归位**：删 `src/Starward.Linux.Codec` 改引原版 dll + 原生库 + resolver，VP9 换 ffmpeg；`Starward.HPatch` 保留；Win2D 面按 Uno 子集补缺口；删 `Vanara`/`H.NotifyIcon`/零引用包；`System.Drawing.Common` → SkiaSharp；补丁级包升级；`CommunityToolkit` 8.3 与阴影一并处理 | 编译 0 错、`dotnet test` 绿；AVIF/JXL 真图解码正确；分块更新能打补丁 | 🟡 部分完成（2026-12-13）：`fb1080a`/`53f1742` Codec 归位（411 测试绿）+ `3a0d7d8` 包升级（Serilog/System.IO.Hashing/Starward.Assets 已升；CommunityToolkit 保持 8.2.251219，8.3 与本 Uno 版本 API 面不兼容，见 `F64`）；VP9 换 ffmpeg、Win2D 面待做（2026-12-13 补：Win2D 面已核查——Uno 7.0.65 的 Win2D 类型全是 `internal`，应用侧不可用，`src/Starward.Linux/Drawing/` 属必需平台层，见 F60） |
| P3 | **工程改造**：上游 `src/Starward/Starward.csproj` 换 `Uno.Sdk` + 单目标 `net11.0-desktop`；删 `Starward.LinuxApp`、`Starward.Launcher`、`Starward.Setup`、`Starward.XamlProbe`、`publish.cs`（`Starward.Setup.Core` 必须留：上游 `Features/Update` 依赖它的类型）；`MergeUpstreamResources()` 随 head 消失；22 个文件 38 处 `#if STARWARD_LINUX` 单向化（`#else` 全删，指令本身也不再需要）；`Starward.Linux/Drawing` 等平台件迁位；入口改为上游 `Program.cs` + `LinuxEntryPoint` | `dotnet run --project src/Starward` 起窗口；`dotnet test` 绿 | ✅ 完成（2026-12-13）：窗口 `1500x845` 真机渲染、`dotnet build Starward.slnx` 0 错、`dotnet test` 411 通过。踩坑：`Uno.Sdk` 关掉版本特性生成 → 上游 `AppVersion` 为空 → UA 非法 → XAML 加载器挂住（F65） |
| P4 | **功能面验收**：按 23 个目录推进 `已纳入编译 → 能运行 → 已验收`，优先 `ViewHost` → `GameSelector` → `GameLauncher` → `GameSetting` → `GameInstall` → `Setting` → 数据面（`Gacha`/`GameRecord`/`SelfQuery`） | 每个目录一条真机截图 + 结论进 `acceptance-table.md` | 🟡 进行中（2026-12-13）：核心四页真机通过 —— `ViewHost`（应用窗口）、`GameSelector`（tile 网格 + 底部渠道 tabs）、`GameLauncher`（横幅/活动公告资讯/计时/安装按钮）、`GameSetting`（四个页签全部渲染）；顺带修掉 `F67` FlipView 面板、`F68` 壁纸解码、`F69` 背景 null NRE。截图 `screenshots/p4-*.png` |
| P5 | **观感对齐**：模糊、字体、控件细节；三处用户报的症状（颜色偏亮、卡片图被等比缩小、没有模糊）逐条对照 | 与上游截图并排看无明显差异；模糊在真实壁纸上可见 | 🟡 基本完成（2026-12-13）：① 颜色——head 的 App 换成继承上游 `Starward.App` 后按 Dark 解析，提示卡 `srgb(40,40,40)`、强调色 `#CBAD8E`（F56/F61）；② 卡片图——`ImageEx.MeasureOverride` 走父级盒子，tile 恢复 `120×120` 居中裁切（F54）；③ 模糊——Acrylic 在真实壁纸上可见（`AcrylicBrush` 走 `DrawEffectBackdrop`，棋盘 A/B 已验）；④ 中英文字体与上游一致（`Microsoft YaHei UI` 回落到系统 CJK 字体，无豆腐块）；⑤ 首页真机截图 `screenshots/p5-home.png`。未做：没有 Windows 侧像素级基线，只能靠人眼对照；`Shell/任务栏`、`Widget` 卡片的观感未逐项比对。另记一条非缺陷：左侧导航项按 `CurrentGameFeatureConfig.SupportedPages` 逐个显隐（`src/Starward/Features/ViewHost/MainView.xaml.cs:218-223`），所以「有些图标不见了」是上游规则 |
| P6 | **结构收口**：环境变量三分类（`R12.7`）；删 `docs/linux-port/uno-patches/`（`patches.md` 改指 fork commit）；`packaging/aur/` 落地 `PKGBUILD`；删过期截图与死链自查 | `grep` 无 `uno-patches/` 引用；`makepkg` 能出包；链接检查 0 断链 | 🟡 部分完成（2026-12-13）：① `grep -rn "STARWARD_" src/` = 0，`GetEnvironmentVariable` 只剩 `HOME`/`PATH`/`XDG_*` 与可注入的读取器（8 处）；② `docs/linux-port/uno-patches/` 已删除，`patches.md`/`README.md` 全部改指 fork commit；③ `packaging/aur/` 落地 `PKGBUILD`、`starward-launcher.sh`（每次启动生成 JXL 裸名软链目录，接 `R11.2` 的两处 `NativeLibrary.Load`）、`starward.desktop`，用 `STARWARD_INSTALL_DIR=<build 目录> bash packaging/aur/starward-launcher.sh` 真机跑通（建库 v24、窗口正常）。④ 运维约定变成可执行断言：`tests/Starward.Tests/LinuxSmoke/PackagingSmokeTests.cs` 5 个用例（`Category=LinuxSmoke`）锁住「启动脚本覆盖全部裸名库」「版本特性仍生成」「无平台开关与 `STARWARD_*`」「无补丁文件引用」「启动脚本语法」。⑤ 截图与死链自查完成：`screenshots/` 从 70 张降到 50 张（删掉 head 时期的 `env-page*`/`settings-*`/`m0-*`/`m1-*`/`game-page*` 等 20 张无引用的孤儿），`docs/linux-port/**` 的 markdown 相对链接 **0 断链**。剩：`makepkg` 实包未跑（需要 Release 产物与 dotnet-sdk 环境） |

已冻结、不进序列：登录类（`R8.1`/`R8.5`）、应用内自更新（`R4.10`）、Windows 目标（`R4.11`）、WebView 子资源拦截（`B6`）。

其余待排：`GameInstall` 的真实下载/暂停/续传/修复（长任务，需单独排时间与目录）；`rt-fallback` 兜底 runner + 组件管理（`R4.8` 排 M2 之后）。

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
| F37 | 上游 `Grpc.AspNetCore` 需要 `Microsoft.AspNetCore.App` 共享框架。**2026-12-08 20:13 复测：本机已装 `Microsoft.AspNetCore.App 11.0.0`（`/usr/share/dotnet/shared`，SDK 11.0.100），`DOTNET_ROOT=/usr/share/dotnet`，应用不再需要 `/tmp/dotnet11` 覆盖层**（该覆盖层已删除）。发布侧仍要声明这个依赖或做自包含发布 |
| F38 | wine 的 `user.reg` 写回必须走「解析 → 改内存 → 原子重写」，`dword:` 值重写前要真解析（惰性字段不触发解析会写成 0）；键名比较只用解析后的反转义结果，别二次反转义 |
| F39 | Skia 后端上 `DisplayArea` 与 `Microsoft.Graphics.Display.DisplayInformation` 都是生成桩：前者抛异常打断 `OnLoaded`，后者被上游 `try/catch` 吞掉 → 页面静默停在初始值。两处都已在 fork 里实现（P19/P20），语义是「单显示器 + SDR」 |
| F40 | `ComboBox`/`NumberBox` 只有在页面自己赋值后才显示设置值；页面加载链一断，界面就停在控件默认值，**不要**据此判断绑定坏了 |
| F49 | Uno 的 `CoreWebView2.Profile` 是**能力接口转发**（`ISupportsWebViewProfile`）：X11 provider 不实现它时，上游 `CutsceneResourceWindow` 的 `Profile.PreferredColorScheme = …` 抛 `NotImplementedException`、被 `catch` 后 `Close()`，窗口一闪就关。定位时以为「`_logger` 在 Linux 无输出」，实际是上游 Serilog file sink 没落盘（见 F52），改用 `Console.Error` 才看到堆栈。fork 已补（P29），窗口可常驻 |
| F50 | X11 provider 的 `WebResourceRequested` **只改写顶层导航**（`TryRewriteForInterception` 由 `ProcessNavigation` 调），页面 JS 发出的 `fetch("https://starward.local/…")` 不会进回环服务器 → 依赖该请求做宿主握手的页面（如过场动画页）永远显示「无法连接 Starward」。要做子资源拦截得走 `webkit_web_context_register_uri_scheme` 或 `send-request` 信号 |
| F46 | 会话锁屏在 Linux 上由 login1 的 `Lock`/`Unlock` 信号取代 `WTSRegisterSessionNotification`：`SessionLockMonitor` 订阅后用上游同一条 `MainWindowStateChangedMessage{SessionLock=true}` 通知（`porting-ledger.md` §2.11）。**2026-12-13 订正**：当时只映射了 Locked、且没跨线程投递，见 F81（含 `Unlocked` → `SessionLock=false` 与真机线程号证据） |
| F42 | 设置页九个子页在不登录的情况下全部读到真实值（版本、数据文件夹、截图目录、语言、下载限速、UIGF 版本），路径统一落在 `<data>/Starward/userdata` 之下；`AdvancedSetting` 显示「已是安装版」是上游非便携分支的固定文案，不是缺陷（证据 `porting-ledger.md` §2.10.1） |
| F47 | 「本地构建的 `Uno.UI.WebView.X11.dll` 会让 WebView 整片白屏」**不成立（2026-12-08 撤回）**：同一台机器上 Debug 与 Release 两种自建件都能渲染本地页面（色数 240、与官方原件同）与远程页面，当日的白屏发生在登录 SPA 上、无法复现为构建问题。`tools/build-uno-fork.sh` 仍不默认重建这个程序集，但需要改它时必须 Release 构建并登记投放（P29） |
| F44 | WebKitGTK 的视图画在独立的 X11 子窗口（`"Uno WebView <n>"`，`Override Redirect: yes`）里：`import -window <子窗口 id>` 才能取到画面。应用本身也是 X11（Xwayland）客户端，所以这个子窗口始终有依附点（旧文写的「Wayland 原生后端时没有依附点」不成立，Uno 7.0.65 没有 Wayland 宿主） |
| F45 | 2026-12-08 曾按「回环同源代理」方向对登录页做过一轮取证（代理、桥诊断、点击试验），经用户裁定后**全部回滚**：代理代码、登录页 Linux 缝、探针分支、当时的 §3.6 与 `porting-ledger` 登录章均已删除（现 `porting-ledger` §2.12 是 2026-12-08 晚新增的 WebView provider 缺口章，与登录无关）；登录类功能继续按 R8.1/R8.5 冻结 |
| F53 | 上游窗口几何走 `AppWindow.MoveAndResize`：Skia 下原是 `[Uno.NotImplemented]` 空操作（fork 补，P30），补完还差单位——`UIScale` 读 `XamlRoot.RasterizationScale`，构造期为 null 退回 1，于是 1200 DIP 被当 1200 物理像素（实测 960 DIP）。`WindowBase.CenterInScreen` 在 `#if STARWARD_LINUX` 下等一次 `Loaded` 重入即修好，修后 `actual=1200x676 scale=1.25 appWindow=1500x845`（`porting-ledger.md` §2.8） |
| F54 | `sc:CachedImage`（继承本地 `ImageEx`）在只给 `Width` 的布局里量到 `120x0`、整块不显示：Skia 的 `Image` 自然尺寸是 0。本地 compat 按位图 `PixelWidth/PixelHeight` 落显式 `Height`（含缓存文件同步解码、`ImageOpened` 早于挂监听两条路径），并在 `OnApplyTemplate` 里重试 `UpdateImage()`。**2026-12-12 改法订正**：落显式 `Height` 会让控件忽略父级格子（`120x67` 扁图）；现改为重写 `MeasureOverride`——父级给了有限约束的方向用它、未约束的方向才用位图比例兜底，真机 12 个 tile 全部 `120x120` 且 `UniformToFill` 正常裁切（`porting-ledger.md` §2.8） |
| F55 | `AcrylicBrush` 的模糊在 Skia 下**可用**：`AlwaysUseFallback=False`、走 `AcrylicMaterialBrush` → `SkiaDrawingSession.DrawEffectBackdrop`；棋盘 A/B（`STARWARD_PROBE_PAGE=acrylic`）左侧棋盘化成平滑渐变、右侧保持锐利。上游观感偏实心是 `TintOpacity=0.6` 叠深色缩略图所致，不是移植缺口 |
| F48 | 第三方「Uno 资产」是编自 Uno 6 的预编译 XAML，Uno 7 的类型改名/降可见性都会在**运行期**才炸（`FrameworkElement.BackgroundProperty` 不存在、`FrameworkTemplateBuilder` 移命名空间、模板工厂构造函数由公开变 internal）。定位靠 `ilpatch --find-type`，修法靠 `--retarget-call` / `--retarget-type` + fork 放开可见性（P22–P24） |
| F27/F28 | Tmds `MessageWriter` 是带偏移的 ref struct，传参即丢正文；`av` 节点必须先写 variant 签名 |
| F51 | GUI 注入可用：`kwin-mcp`（KWin EIS，逻辑坐标）、`dotool`（uinput，账号需在 `input` 组、`/dev/uinput` 可写）、`xdotool`（XTest，需 `DISPLAY` 与 `XAUTHORITY`）三条都能把指针事件送进 XAML 树（实测 `pointer pressed 541.6,389.6` 与 `541.6,329.6`）；应用是 Xwayland 客户端，不是 Wayland 原生窗口。历史上两版相反结论都是取证错误：shell 缺 `WAYLAND_DISPLAY`/`XAUTHORITY`，以及默认构建覆盖了 spike 二进制 |
| F52 | 上游 Serilog 的 file sink 指向 `<CacheFolder>/log/Starward_<yyMMdd>.log`（`src/Starward/AppConfig.ServiceProvider.cs:57-64`），我们没替换它；真机上该目录被创建但**文件为空**——sink 静默失败（Serilog 默认吞掉 sink 异常，需开 `Serilog.Debugging.SelfLog` 才能看到）。不要据此说「上游没有日志」 |
| F56 | **主题/颜色走的是 Light**：上游 `src/Starward/App.xaml.cs:35` 在自己的 `App()` 里设 `RequestedTheme = ApplicationTheme.Dark`，而 head 的 `App` 没设；`MergeUpstreamResources()` 只并**扁平键**，上游 `App.xaml:72-97` 的 `ThemeDictionaries`（强调色 `#CBAD8E`）与 `:11-14` 的 `MergedDictionaries`（`CompactCheckBoxStyle`）全没并进来。真机取样：提示卡背景 `srgb(223,223,223)`、选中框描边 `#9D5D00`（系统默认橙）。**2026-12-12 已解决**：head `App` 继承上游 `Starward.App` 后主题即 Dark，真机取样提示卡 `srgb(40,40,40)`、强调填充 `#CBAD8E`（见 `F61`）|
| F57 | `Starward.Codec 0.5.2` 是**纯托管壳**（`lib/net10.0-windows7.0/Starward.Codec.dll` 只引 `System.*`，无 WinRT/COM），`DllImport` 目标是 `jxl`/`avif`/`uhdr`/`lcms2`/`jxl_threads`/`jxl_cms`/`VP9DecoderMFT.dll`。本机 `libjxl 0.13.0`、`libavif 1.4.2`、`lcms2 2.20` 已装，`libultrahdr 2.0.2` 在 `extra` → **原版 dll + 系统库 + resolver 即可**，不需要反编译副本（`src/Starward.Linux.Codec/` 应删） |
| F58 | `Starward.HPatch 0.1.1` 是纯托管 hdiff 补丁引擎（`Hdiff13Patcher`/`ByteRle`/`PrefixStream`/`PatchEngine`，无 DllImport），被 `Starward.GameInstall/Step/ChunkUpdateStep.cs:193,199`、`PackageUpdateStep.cs:218` 等使用 → **必须保留**（此前“零引用”的判断是 grep 错） |
| F59 | 上游两个文件直接 `using Starward.Linux.Drawing`（`Features/Codec/HDR10GammaEffect.cs`、`Features/Screenshot/ImageViewWindow2.xaml.cs`），而该目录在 head 里 → 删 head 前必须把 **2026-12-12 已迁**：两个类型现在在 `src/Starward.Linux/Drawing/`（`Matrix5x4Factory` 返回 `EffectColorMatrix`、不再引 Win2D；`EffectColorMatrix` 去掉依赖 Win2D 的隐式转换，改由 `ScreenCaptureService.cs` 顶部 `#if STARWARD_LINUX using Matrix5x4 = …` 别名接住 `new Matrix5x4(20 args)`），`grep -rn Starward.LinuxApp src/Starward` 为空 |
| F60 | Uno 7.0.65 的 Win2D 源码（`~/projects/github/uno/src/Uno.UI.Composition/Win2D/Microsoft/Graphics/Canvas/**`）在 Skia 上有真实实现，但**类型全是 `internal`**：`Assembly.GetExportedTypes()` 从 `Uno.UI.Composition.dll` 只导出 `Microsoft.Graphics.Canvas.Effects.Matrix5x4`（2026-12-13 实测），应用工程用不到。所以期望的「先用 Uno 自带的 Win2D 子集」在 7.0.65 不成立，`src/Starward.Linux/Drawing/`（约 40 个 `Canvas*`/`Effect*` 类型，Skia 实现）就是必需的平台层，不是重复实现 |
| F61 | **第二个 `Application` 实例不能拿来取资源**：`Application` 的构造函数会 `SetCurrentApplication(this)`（`src/Uno.UI/UI/Xaml/Application.cs:788` → `Application.Alc.cs:46`），`Application.Current` 从此指向那个临时实例；随后 `new Window()` 在 `DisplayInformation` 初始化里经 `X11Helper.XamlRootHostFromDisplayInformation`（`src/Uno.UI.Runtime.X11/X11_Bindings/X11Helper.cs:140-152` → `Window.GetFromAppWindow`，`src/Uno.UI/UI/Xaml/Window/Window.cs:137-144`）找不到宿主，抛 `X11DisplayInformationExtension couldn't find a X11XamlRootHost.`。正解是让 head 的 `App` **继承**上游 `Starward.App`（上游构造函数自己加载 App.xaml 并设 Dark），head 不再有自己的 `App.xaml`；生成的 `InitializeComponent()` 在基类里是 `private`，派生类调不到也不该重复调 |
| F62 | `Starward.Codec 0.5.2` 只发 `net10.0-windows7.0`，所以要分**两条**取法：`DllImport` 名靠 `CodecNativeLibraries`（`src/Starward.Linux/Codec/`）映射到 `libjxl.so.0.13` 一类 soname——.NET 不会自己补 `lib`/`.so`；而 `JxlParallelRunnerNativeMethod` 用 `NativeLibrary.Load("jxl_threads")` **显式**加载，解析器拦不到，必须让 `tools/codec-shims.sh` 生成的裸名软链目录出现在 `LD_LIBRARY_PATH`（AUR 启动脚本负责，P6）。真图验收：JXL/AVIF 2048×1152 均解出像素 |
| F63 | `libultrahdr` 缺失时构造 `UhdrEncoder` 不是"抛异常了事"：半构造对象的**终结器**会再碰一次原生库，异常落在终结器线程上无人接 → 整个进程结束（`dotnet test` 全套 `Test Run Aborted` 的真因，`--blame` 每次指向不同测试）。因此**先查能力再构造**：`UltraHdrSupport.IsAvailable`（纯托管 `NativeLibrary.TryLoad`）+ `ImageSaver.SaveAsUhdrAsync` 的 `#if STARWARD_LINUX` 门控；上游解码侧 `ImageLoader.LoadJpegAsync` 已用 `try { } catch { }` 包住 |
| F64 | CommunityToolkit.WinUI 的 Uno 目标构件与 Uno 7.0.65 的 API 面不一致：8.3.261208 要求 `Microsoft.UI.Xaml.FrameworkTemplateBuilder`（Uno 7.0.65 已把它放到 `Uno.UI`）与 `FrameworkElement.BackgroundProperty`（Uno 只在 `Control`/`Panel`/`Border` 声明），8.2.251219 也要求前者，所以凡是用 `cwc:Segmented` 的页面都在实例化控件时抛 `TypeLoadException: Could not load type 'Microsoft.UI.Xaml.FrameworkTemplateBuilder'`。包内只有 `.pri`、无 XAML 源，肇事代码在包自带的生成资源里，改不动包；本次试过的两条 fork 兜底都记录在此：补 `FrameworkElement.BackgroundProperty` 别名可用（MissingMethodException 消失），但再补 `Microsoft.UI.Xaml.FrameworkTemplateBuilder` 委托会把 Uno 自身 `XamlObjectBuilder.cs:231-233` 的重载解析带偏（同名类型在同一命名空间根下被优先选中），已全部回退。结论：**保持 8.2.251219 是当前唯一稳定组合**，两个页面（`GenshinBeyondGachaPage`/`StygianOnslaughtPage`）记入阻塞，待 Uno 或 Toolkit 一侧对齐版本 **2026-12-13 更新**：其中 `FrameworkElement.BackgroundProperty` 这一半已由 fork `07aa7db3` 补上（补丁 P31），`Segmented` 页面不再因 `MissingMethodException` 打不开；`FrameworkTemplateBuilder` 那一半仍不兼容，所以 CommunityToolkit 继续留在 8.2.251219。 `FrameworkElementShimTests` 锁住该成员存在。 |
| F65 | `Uno.Sdk` 默认关掉 `GenerateAssemblyVersionAttribute` 与 `GenerateAssemblyInformationalVersionAttribute`（`dotnet msbuild -getProperty:` 实测两者为 `false`）。上游 `AppConfig.AppVersion` 读 `AssemblyInformationalVersionAttribute`，于是变成空串：日志打「Welcome to Starward v」、`HttpClient` 的 UA 变成非法值 `Starward.Debug/`，`DefaultRequestHeaders.Add` 抛 `FormatException: The format of value 'Starward.Debug/' is invalid.`。这个异常发生在 `MainView` 构造函数里、即 XAML 加载器的实例化过程中，**加载器不把它抛出来而是挂住**：主线程停在 X11 `RunLoop` 的 `Thread.Sleep`，窗口 `IsUnMapped`，栈上没有任何托管帧——现象像死锁，实为一次被吞掉的异常。修法：`src/Starward/Starward.csproj` 显式打开这两个生成开关（P3） |
| F66 | P3 之后上游文件里**没有条件编译**：22 个文件 38 处 `#if STARWARD_LINUX` 全部单向化，`#else` 分支与指令本身一起删除（269 行），`STARWARD_LINUX` 常量不再定义。`using Matrix5x4 = Starward.Linux.Drawing.EffectColorMatrix;` 这类别名改为无条件 |
| F67 | 游戏设置对话框右侧全空 / 只换高亮不换页：`GameLauncherSettingDialog.xaml` 原来给 `FlipView` 指定了 `ItemsPanelTemplate`。**2026-12-13 订正**：真正的病因在“覆盖 `ItemsPanel`”本身——把那段 `ItemsPanel` 整段删掉、用 Uno 的默认面板后，五个 `FlipViewItem` 全部实例化，`NavigationView_ItemInvoked` 里的 `SelectedIndex++` 也真的翻页（真机逐页验证：基本信息 / 启动设置 / 自定义背景，内容各不相同）。此前“换成普通 `StackPanel`”只是治了“空白”，翻页仍旧失效，是一条错误的修法 |
| F68 | Uno 未实现 `Windows.Graphics.Imaging.BitmapDecoder.CreateAsync`，壁纸路径直接抛 `NotImplementedException`：`AppBackground.SetImageBackgroundAsync` 失败后不设 `BackgroundImageSource`，`AppConfig.SetBg` 也不写，所以「上次的背景图」永远恢复不了、强调色也不更新。已改为 `BitmapImage.SetSourceAsync`（Uno 的 Skia 解码，webp 也吃）+ `PixelSampler.TryReadBgra`（`src/Starward.Linux/Imaging/PixelSampler.cs`，Skia 缩到 256 边）喂 `AccentColorHelper.GetAccentColor(byte[], w, h)`；修后真机 `Setting` 表写入 `Bg\|hk4e_cn-…\|<hash>.webp`，背景图正常显示 |
| F69 | `BackgroundService.GetLastAppBackgroundFile(GameId)` 没挡 null：启动时 `CurrentGameId` 还是 null，`AppConfig.GetBg` 里 `gameId.ToString()` 直接 NRE（`AppConfig.Setting.cs:344`），启动日志一条 EROR。同文件里的 `TryGetCustomBgFilePath` 本来就挡了 null，这里补同样的判断（等价于上游自己的写法） |
| F70 | Win2D 的 `CanvasImageSource` 不能当 XAML 图像源用：它是 `Microsoft.UI.Xaml.Media.ImageSource` 子类，但 Uno 的渲染管线只认自己实现的图像源，`Image.Source = CanvasImageSource` 一帧都画不出来（帧回调 30+ 次/秒、界面纹丝不动）。视频壁纸因此改走 `WriteableBitmap`：`AppBackground.xaml` 新增 `Image x:Name="VideoOutput"`，每帧写 `PixelBuffer` 后 `Invalidate()`（`WriteableBitmap.TryOpenSourceSync` 在 Skia 下走 `CompositionImageSurface.CopyPixels`，真机会动，11.3% 像素/2 s 变化）。另外 `MediaPlayer.CopyFrameToVideoSurface` 在 Skia 是 `TryRaiseNotImplemented`，解码改 libvlc（§2.15） |
| F71 | 自定义背景导入必然失败：`BackgroundService.CheckBackgroundFileAvailableAsync`（`src/Starward/Features/Background/BackgroundService.cs:324`）用 `BitmapDecoder.CreateAsync` 校验图片，Uno 未实现（`NotImplementedException`），真机点“选择”后对话框报“发生未知错误”。改为图片走 `PixelSampler.TryReadBgra`（Skia）、视频只确认可读（解码归 libvlc），失败抛 `InvalidDataException` |
| F72 | `PixelSampler` 曾把 `new SKImageInfo(0, 0, Bgra8888, Premul)` 传给 `SKBitmap.Decode`：Skia 将其视为“目标尺寸”，宽高为 0 时**恒定返回 null**，于是强调色取不到、自定义背景校验也永远失败。改为 `SKBitmap.Decode(data)` 按文件自身格式解码，色彩类型在 `Normalize` 里统一。`tests/Starward.Tests/Imaging/PixelSamplerTests.cs` 用 png/jpg/webp/bmp 四种夹具锁住该行为 |
| F73 | 启动器配置面板（`LauncherConfigView`）里鼠标滑过游戏卡片，背景只出现一次、之后再划任何卡片都不显示：`src/Starward.Compat/ImageEx/ImageEx.cs` 只用 `BitmapImage.ImageOpened` 判定加载完成（`OnBitmapOpened` → `RaiseOpened`）。Skia 下解码缓存的命中会在 `new BitmapImage(uri)` 构造函数里同步完成，那个实例之后不再触发 `ImageOpened`，控件因此停在 `Loading` 状态；模板里 `Image` 的 Opacity 基础值 0，离开 `Loaded` 后动画值被回收成 0，背景就整块透明（看到的是页面自身的模糊背景）。先由 x:Bind 生成代码排除绑定猜想（Uno 生成的就是 `Mode = BindingMode.OneWay`，`LauncherConfigView_28961…cs:975`），再按真机埋点定位到事件缺失。修法：新增 `CompleteLoad()`（一次性）并把模板 `Image.ImageOpened`（每次赋 Source 都会触发）也作为完成路径，失败路径同样置位，只改兼容层不动上游 XAML。真机连划 6 次（绝区零 / 星穹铁道 / 崩坏3 / 星布谷地 / 绝区零 / 星穹铁道，含缓存命中重扫）每次背景都换且清晰：`screenshots/launcher-config-hover-zzz.png`、`launcher-config-hover-hsr.png`、`launcher-config-hover-bubu.png` |
| F74 | 平台层曾并行实现上游已有功能：`src/Starward.Linux` 的 `Gacha/`（9 文件 1346 行）、`GameRecord/`（2 / 493）、`PlayTime/PlayTimeService.cs`（1 / 181）、`Ui/PageNavigation.cs`（1 / 44）、`Hosting/CoreClientFactory.cs`（1 / 99）、`GameSetting/{GraphicsSetting,VoiceLanguageSetting}.cs`（2 / 462）、`GameInstall/`（3 / 592）共 **19 文件 3217 行**，上游 `Features/` 下已有同职责实现（`GachaService`/`GameRecordService`/`PlayTimeRecordService`/`GameSettingService`/`GameInstallService`），应用运行时一处都不走，只被「为它们自己写的」测试引用。已于 2026-12-13 连同 16 个测试文件 + `GameIconServiceTests` 里 1 个依赖 `CoreClientFactory` 的联网用例删除，`dotnet build` 0 错、`dotnet test` 基线 **424 → 312**（commit 见 `git log`）。保留项及理由：`Gamepad`/`Update`/`Widget`/`Accounts`/`Imaging` 属 §2.13 既定「平台替代」（`Update` 待接进上游 `UpdateService`）；`Tray`/`Passport`/`Web/LocalContentHost.cs` 待接线或待议；`Interop/WinRtCastExtensions.cs` 是活码。两条判据教训：① 可达性不能只按类型名匹配——`WinRT.CastExtensions.As<T>()` 是扩展方法，被上游 7 处按**方法名**调用（`Features/Background/AccentColorHelper.cs:40`、`Features/Codec/ImageThumbnail.cs:144,187`、`Helpers/AccentColorHelper.cs:37`、`Helpers/SystemBackdropHelper.cs:89,130`、`Features/Screenshot/ScreenCaptureHelper.cs:101,118`、`Features/Screenshot/ScrollViewerExtensions.cs:20,26`），一度被误判为零引用；② **被测试钉住 ≠ 活代码**——自证测试会伪造出“有引用”的假象，判据是「应用运行时是否走到」，不是 `grep` 命中 |
| F80 | **退出路径绕过 `App.Exit`**：`src/Starward/Features/ViewHost/MainWindow.xaml.cs` 的关闭处理曾把上游 `App.Current.Exit()` 换成 `Starward.Linux.Platform.AppLifecycle.RequestExit()`，而 `src/Starward.Linux/Platform/AppLifecycle.cs:37-41` 那个事件**没有任何订阅者** → 直接 `Environment.Exit(0)`，跳过 `App.Exit`（`src/Starward/App.xaml.cs:179-196`）里的关窗（`MainWindow.Close`/`SystemTrayWindow.Close`）、`GamepadController.RestoreGamepadGuideButtonForGameBar()`、`AppInstance.GetCurrent().UnregisterKey()`、`DatabaseService.AutoBackupToAppDataLocal()` 与 `Application.Current.Exit()` 的 dispatcher 关停；日志与游玩时长数据同样被硬杀打断。修法：恢复上游语义——`AppWindow.Closing` 里先 `args.Cancel = true`（X11 主机 `SupportsClosingCancellation => true`），再按 `CloseWindowOption` 走 `Hide()` 或 `App.Current.Exit()`；`AppLifecycle.cs` 只剩退出这一个用途，**整个删掉**（`grep -rn AppLifecycle src tests` 无引用）。证据（`XDG_DATA_HOME=/tmp/semfix-e1`，`env -u MANGOHUD DISPLAY=:0 …`）：日志 `[close] close request from the compositor, option=Exit` → `[close] exiting through App.Exit: windows closed, instance key unregistered, database flushed`；运行中 `/run/user/1000/uno-appinstance/Starward.Main.sock` 存在、关闭后消失 ⇒ `AppInstance.UnregisterKey()` 真的执行了；`CloseWindowOption=Hide` 时日志 `[close] … option=Hide`、窗口 unmapped、进程存活 ⇒ cancel 生效。进程结束方式仍有缺陷，见 F84 |
| F81 | **锁屏监视只发 Locked、且跨线程直接发消息**：`MainWindow.xaml.cs:53-56` 挂的是匿名 lambda，只发 `SessionLock=true`、无退订；`src/Starward.Linux/Platform/SessionLockMonitor.cs:58-72` 在 D-Bus 连接线程上直接 `Locked?.Invoke`，而接收方 `AppBackground.xaml.cs`、`GameBannerAndPost.xaml.cs`、`GameLauncherPage.xaml.cs` 都是 UI 对象（跨线程访问），且 `Unlocked` 无人订阅 ⇒ **锁屏一次后视频壁纸/横幅永久暂停**。修法：`Locked`/`Unlocked` 各一个命名处理函数，两个方向都映射（`Unlocked` → `SessionLock=false`，窗口可见时顺带 `Activate=true`）；事件回调里先 `DispatcherQueue.TryEnqueue` 再发消息；`Closed` 时退订（`MainWindow_Closed`）。证据（应用本体 + 自注入信号）：`gdbus emit --session --object-path /org/freedesktop/login1 --signal org.freedesktop.login1.Manager.Lock` → `[session] lock signal delivered on thread 19` / `[session] locked, pausing the background (dispatched to thread 10)`；`…Manager.Unlock` → `[session] unlock signal delivered on thread 19` / `[session] unlocked, visible=True, resuming the background (dispatched to thread 10)`。D-Bus 读线程(19) ≠ dispatcher 线程(10)，两个方向都到达；`AppBackground` 的恢复由 `SessionLock=false` 触发 `SetPaused(false)`（消息处理链 `MainWindowStateChangedMessage` → `AppBackground`） |
| F82 | **`WindowBase` 的三处半截改动**（`src/Starward/Features/WindowBase.cs`）：① `Minimize()` 被换成 `AppWindow.SetPresenter(Overlapped)`，不最小化；② `SetIcon` 里第一段 `return;` 之后的上游 `LoadIcon`/`DestroyIcon` 13 行成了不可达死代码；③ 删掉了 `IsMaximizable=false; IsResizable=false`（主窗口变可缩放，上游是固定尺寸）。复核结论：**Minimize 不该按「后端没有最小化 API」登记例外**——Uno 的 `OverlappedPresenter` 有 `Minimize()`，`src/Uno.UI.Runtime.X11/UI/Windowing/X11NativeOverlappedPresenter.cs` 用 `XIconifyWindow` + `XFlush` 发 ICCCM `WM_CHANGE_STATE: IconicState`，合成器随后置 `_NET_WM_STATE_HIDDEN`，是真最小化。修法：`Minimize()` → `presenter.Minimize()`；死代码删除；`IsMaximizable/IsResizable=false` 照上游恢复到 `MainWindow` ctor。证据：`xwininfo`/`xprop` 于真机窗口（`0x1600002`，1800×978）：`_MOTIF_WM_HINTS = 0x3, 0x2c, 0xff` —— functions `0x2c` = CLOSE|MINIMIZE|MOVE，RESIZE(0x2) 与 MAXIMIZE(0x10) 均未置位，即 `IsResizable=false`/`IsMaximizable=false` 已生效；同一条 ICCCM 请求（`xdotool windowminimize <wid>`）后 `_NET_WM_STATE = _NET_WM_STATE_HIDDEN`、`Map State: IsUnMapped`，证明该请求在本机合成器上确实最小化。`Minimize()` 唯一调用点是 `MainWindow.OnGameStarted` 的 `StartGameAction.Minimize`，真机点选需要真启动一款游戏，本轮未执行 |
| F83 | **视频壁纸信号量泄漏**：`src/Starward/Features/Background/AppBackground.xaml.cs` 的 `VideoWallpaper_FrameReady` 里 `_videoSemaphore.Wait(0)` 成功后若 `DispatcherQueue?.TryEnqueue(...)` 返回 false（关机/窗口销毁中），lambda 永不执行 → `finally` 不跑 → 信号量永久占用 → 之后每帧都 `Wait(0)` 失败，视频壁纸卡在第一帧不自愈。上游原写法有 `?? false` 兜底。修法：`bool queued = dispatcherQueue is not null && dispatcherQueue.TryEnqueue(...)`，`if (!queued)` 时**当场 `Release()`** 并记一次 WARN（`_videoFrameDropped` 保证一次运行只记一行，恢复入队后复位）。证据等级：代码级（与上游同形）+ `flock … dotnet build`、`dotnet test` 全绿；**没有运行时断言行**——失败分支要求 dispatcher 在关机/销毁期拒绝入队，无法稳定构造；而正常帧路径在隔离数据目录里也没跑起来（把 `Setting` 表 `Bg` 改成 `bg/` 里的 webm、`GameBackground` 改成 `1;<uid>` 后重启，主窗口仍停在静态启动页 banner——`import -window <wid>` 拍到的是启动页原图，说明帧回调从未进入，复现目录 `/tmp/semfix-e1`），所以本条是「按上游恢复兜底」，不是实测修复 |
| F84 | **卸载期的原生 abort（未修，不属本轮四条）**：`App.Exit` 执行完之后进程仍以 134 结束——`double free or corruption (out)`（`MANGOHUD=1` 时是 `libMangoHud` 里的 SIGSEGV）。gdb（`handle SIG34…SIG54 nostop noprint pass`）栈：`pthread_kill → raise → abort → libc → libnvidia-glcore.so.620.85.02 → libvulkan.so.1 → vkDestroyDevice`，线程是 `.NET TP Worker`，来自 `X11XamlRootHost` 的 `Closed` 续体（`_renderer?.Dispose()` → `X11VulkanGraphicsContext.Dispose` → `VulkanContext.Dispose`）。`VulkanContext.Dispose` 与 `VulkanDisplay.Dispose` 的销毁顺序（`DeviceWaitIdle` → image views → swapchain → pool → surface → `vkDestroyDevice`）本身没有问题，判为 NVIDIA 驱动/Uno 卸载路径问题，**不在本轮「移植改写了上游语义」的范围内**，未改代码；当年的 `Environment.Exit(0)` 只是把这个 abort 掩盖成了「正常退出」。复现：`env DISPLAY=:0 XAUTHORITY=/run/user/1000/xauth_ELYtCs XDG_DATA_HOME=/tmp/semfix-e1 ./src/Starward/bin/Debug/net11.0-desktop/Starward`，`wmctrl -i -c <wid>` 并以 `CloseWindowOption=Exit` 收尾 |
| F85 | 注册表层只映射了中文服键（`Software\miHoYo\原神` 等 4 条），国际服键（`Genshin Impact`、`Cognosphere\Star Rail`、`ZenlessZoneZero`、`Honkai Impact 3`/`3rd`、`崩壊3rd`、`붕괴3rd`、`HYP\1_1`、`Cognosphere\HYP\1_0`、`云·原神`）**没有映射**，`LinuxRegistry.ResolvePath` 于是把它们拼到 `<data>/user.reg`（应用自己的 hive）：写成功、游戏读不到、读取回默认值，表现为「设置页保存成功但游戏内无效」。修法：映射表搬到 `src/Starward.Linux/Registry/GameRegistryKeys.cs`（14 条，最长键优先，键与 `src/Starward.Core/GameRegistry.cs` 的 `GamePath_*` 一一对应；`bh3_jp` 与 `bh3_tw` 共用 `崩壊3rd` 键无法区分，已注释），前缀内路径统一由 `WinePrefixLayout` 给出（`<prefix>/user.reg`，`drive_c`/`system.reg` 同根）；`Software\miHoYo\*`、`Software\Cognosphere\*` 下**未映射**的键抛 `RegistryKeyNotMappedException` 而不是静默落应用 hive。证据：`tests/Starward.Tests/Registry/LinuxRegistryPrefixTests.cs` 逐键跑 `Every_client_key_writes_into_its_own_prefix`（10 组 InlineData）、`An_unmapped_game_key_throws_instead_of_writing_the_app_hive`、`Application_keys_still_use_the_app_hive`；`tests/Starward.Tests/LinuxSmoke/RegistryPrefixSmokeTests.cs` 在 `/tmp` 造 `prefixes/hk4e_global/pfx/{system.reg,drive_c}` 后写入并打印落盘结果：`written to …/prefixes/hk4e_global/pfx/user.reg (exists: True)`、`app hive …/user.reg (exists: False)`，`user.reg` 内为 `[Software\\miHoYo\\Genshin Impact]` + `"GraphicsQuality"=dword:00000004` |
| F86 | `WineRegistryFile.WriteAtomic` 会 `Directory.CreateDirectory`，写一个没启动过的游戏时凭空造出只含 `user.reg` 的裸 `pfx/`；`STEAM_COMPAT_DATA_PATH` 随后指向这个半成品前缀，Proton 不再初始化它，游戏同样读不到设置。修法：`WriteAtomic` 目录不存在时抛 `DirectoryNotFoundException`；`LinuxRegistry` 的写路径先过 `RegistryLocation.EnsurePrefixInitialized` → `WinePrefixLayout.IsInitialized`（目录存在，且 `system.reg` 或 `drive_c` 存在才算 Proton 建过），否则抛 `WinePrefixNotInitializedException`，由上层提示「先启动一次游戏」。证据：`Writing_into_a_prefix_proton_has_not_built_throws_and_creates_nothing`（断言目录仍不存在）、`A_half_built_prefix_with_only_user_reg_is_refused`、`tests/Starward.Tests/Registry/WineRegistryFileTests.cs` |
| F87 | 应用内更新通道与用户裁定冲突：`Features/Update/UpdateService.cs` + `UpdateWindow` 仍在查 GitHub release 并下载 **Windows 安装包**，而 `src/Starward.Linux/Update/{UpdateChecker,AurPackageClient}.cs` 是死代码。修法（`R4.10`）：`UpdateService` 改为只持有 `UpdateChecker`，新增 `CheckForUpdateAsync()` 返回 `UpdateStatus`（AUR RPC `https://aur.archlinux.org/rpc/v5/info`，包名依次试 `starward-bin`/`starward`/`starward-git`），有更新时用 `InAppToast` 提示「运行 `pacman -Syu` 更新」；`CheckUpdateAsync(bool)` 保留签名（`ViewHost/MainView.xaml.cs:409` 不可改）但恒返回 `null`，即不再有可下载的 release；`UpdateWindow` 从「下载/忽略版本/立即重启」改成只显示版本号、AUR 包页面链接与 `pacman` 提示；`SetupService`/`UpdateState`/`FileSliceStream` 与 `AppConfig` 里的 `SetupService`/`ReleaseClient` 注册一并删除。证据：`tests/Starward.Tests/Update/AurUpdateChannelTests.cs`—`The_check_only_ever_talks_to_the_aur` 断言所有请求 host 都是 `aur.archlinux.org`、无一含 `github`、且带 `arg[]=starward-bin`；`A_newer_aur_package_is_reported_with_a_pacman_hint` 断言文案含 `pacman`；`--filter Update` 16 passed。注：本机到 AUR 的 TLS 实测不可达（`curl: (35) TLS connect error: unexpected eof`，同日 `api.github.com` 200），真实网络往返属「待验」，RPC 契约由 `AurPackageClient` 单测（`Client_parses_package_fields`、`Network_failure_is_reported_not_thrown`）锁住 |
| F88 | `DriveHelper.IsDeviceSeekPenalty` 拿 `DriveInfo.Name`（挂载点，Linux 上是 `/`）去拼 `/sys/block//queue/rotational`，路径恒不存在 → 恒 `null`；`IsDeviceRemovableOrOnUSB` 因此基本恒 `false`。修法：新增 `src/Starward.Linux/Storage/LinuxBlockDevice.cs`，从 `/proc/self/mounts` 定位最长前缀挂载点 → 取 `sysfs` 的 `dev` 主次号 → `/sys/dev/block/<major>:<minor>` 软链解析到整盘目录 → 读 `queue/rotational`、`removable`，并沿 `/sys/devices` 路径查 `usb` 段；认不出设备返回 `null`（未知），不再谎报 `false`。证据：`tests/Starward.Tests/LinuxSmoke/BlockDeviceSmokeTests.cs` 真机输出 `/ rotational=no removable=no`，8 个挂载点（`/`、`/home`、`/root`、`/srv`、`/var/cache`、`/boot`、`/var/log`、`/var/tmp`）均解析到 `…/nvme/nvme0/nvme0n1`；纯逻辑用例 `tests/Starward.Tests/Storage/LinuxBlockDeviceTests.cs` 用假 sysfs/mounts 覆盖机械盘、U 盘、认不出设备三种情形 |
| F89 | `Games/GameLaunch.cs` 启动前没有同前缀进程预检，与 `AGENTS.md`「prefix 模型」的硬性要求冲突（反作弊不放行同 prefix 的并发启动）。修法：新增 `src/Starward.Linux/Games/PrefixProcesses.cs`——扫 `/proc/<pid>/environ`，认 `WINEPREFIX`、`STEAM_COMPAT_DATA_PATH`（含其 `/pfx`）、`STARWARD_WINE_PREFIX`，路径归一后比对；扫描逻辑抽成纯函数 `Find(IEnumerable<RawProcess>, string winePrefix)` 可注入；`GameLaunch` 在 `ProtonSession.Build` 之后、拉进程之前调用，命中即抛 `PrefixBusyException`（消息含 pid 与「先退出已在运行的游戏」）。证据：`tests/Starward.Tests/Games/PrefixProcessesTests.cs` 7 用例，全部在 `/tmp` 造 `/proc/<pid>/{cmdline,environ}` 样本目录并走真实 `ProcFsProcessSource`；`PrefixProcessesTests` 7 passed；`tests/Starward.Tests/LinuxSmoke/PrefixProcessSmokeTests.cs` 在真机 `/proc`（378 个进程）上跑同一扫描返回 0 |
| F90 | **托盘实现存在但从未启动**（根因）：`src/Starward/Features/ViewHost/MainWindow.xaml.cs` 的 ctor 里上游 `App.Current.EnsureSystemTray()` 被换成一句注释「托盘属于移植自己的 SNI host，随应用启动」，而**启动链（`Program.cs` / `LinuxEntryPoint` / `LinuxStartup`）里没有任何一处启动 `Starward.Linux.Tray`** → 683 行的 SNI 实现（`TrayService` / `StatusNotifierItemHost` / `DbusMenuHost` / `TaskbarIcon`）与它 9 个通过的单测全是死代码，真机上托盘图标从不出现，`CloseWindowOption=Hide` 于是等于「关掉窗口就找不回来」；那句话与事实相反，是这条缺陷的直接来源。修法（接法选 **(a)**：保持上游代码路径执行）：`App.EnsureSystemTray()` 回到 `MainWindow` ctor 的调用点，内部改为 `m_SystemTrayTask ??= StartSystemTrayAsync()`（第二个调用者共享同一 Task，幂等），`TrayService.StartAsync` 拿 `Tray/SystemTrayMenu.Build(Lang.MainPage_Launcer, Lang.Common_Exit)` 两行菜单——`show-main-window` → `EnsureMainWindow()`、`exit` → `Exit()`，与上游 `SystemTrayWindow.xaml` 的两个按钮（`ShowMainWindowCommand` / `ExitCommand`，文案同取 `Lang`）一一对应；上游**没有**「各游戏快捷启动」行，故不新增。`App.OnLaunched` 的 `--hide` 分支原 `new SystemTrayWindow()` 同样改为 `EnsureSystemTray()`；`App.Exit` 置 `IsExiting` 并在关窗前 `DisposeAsync` 掉 SNI 项（面板上的图标随之消失），`MainWindow.AppWindow_Closing` 在 `IsExiting` 时**不 cancel**（Uno X11 进程在最后一个窗口销毁时结束，`Application.Exit()` 本身不终止进程，见 F84 的收尾说明），其余情况照 F80 语义 `args.Cancel = true` 后按选项 `Hide()` / `Exit()`。窗口显隐另有一处真缺陷，见 F91。证据（真机 `:0`，`XDG_DATA_HOME=/tmp/sw-trayv`）：`busctl --user list` → `org.kde.StatusNotifierItem-476515-1  476515  Starward  qie2035  :1.1848`；`Properties.GetAll org.kde.StatusNotifierItem` → `Id=starward`、`Title=Starward`、`Status=Active`、`Category=ApplicationStatus`、`IconName=starward`、`Menu=/MenuBar`；`RegisteredStatusNotifierItems` 含 `org.kde.StatusNotifierItem-476515-1/StatusNotifierItem`（本机 KDE 的 `StatusNotifierWatcher` 在跑）；`GetLayout 0 -1` 两行 `启动器`(id 1) / `退出`(id 2)；`CloseWindowOption=Hide` 时 `wmctrl -c` → `Map State: IsUnMapped`、`wmctrl -l` 任务栏 0 项、进程存活；`Event 1 clicked` → `IsViewable`（`screenshots/tray-menu-restored.png`）；`Activate` → `IsViewable`；`Event 2 clicked` → 进程退出、`busctl` 里 SNI 项归零。两条宿主侧差异记录在案：`dbus-send` **不加 `--print-reply`** 时 `Tmds.DBus` 不把 `NoReplyExpected` 的调用派发给 `IPathHandler`（面板发 `Event` 都等回复，故非缺陷）；`busctl get-property`（走 `Properties.Get`）报 `Remote peer disconnected`，因为 shim 只实现了 `GetAll`。测试 `tests/Starward.Tests/Tray/SystemTrayMenuTests.cs` 5 passed，全量 `flock … dotnet test` 356 passed / 0 failed |
| F91 | **窗口藏得下、回不来**（F90 接通托盘后暴露）：① `WindowBase.Hide()` 调 `AppWindow.Hide()`，而它是 `[Uno.NotImplemented]`（`Microsoft.UI.Windowing.AppWindow.Hide`，编译期 `Uno0001`、运行期空操作），所以「最小化到托盘」只是取消关窗、窗口照旧可见；② 就算补上映射，`X11WindowWrapper.ShowCore` 只在第一次 `Show` 时 `XMapWindow`（`WasShown` 之后不再映射），第二次 `Show()` 也是空操作；③ `WindowBase` ctor 里的 `WindowHandle=(IntPtr)AppWindow.Id.Value` 取到的是 Uno 的**递增窗口号**（实测 `AppWindow.Id.Value` = 2 → `0x2`），不是 X11 窗口 id，任何按它做的 X 调用都会打错对象。修法：新增 `src/Starward.Linux/Platform/X11WindowId.cs`（纯反射取 `AppWindow.NativeAppWindow.NativeWindow.WindowId`，不新增对 Uno 的编译期依赖；取不到返回 `Zero` 并 `Debug.WriteLine`）与 `src/Starward.Linux/Platform/X11WindowVisibility.cs`（`Hide` = `XUnmapWindow` + `XSync`；`Show` = `XMapWindow` + `XSync` + 30 ms 后**再** `XMapWindow`，然后 `XRaiseWindow` / `XSetInputFocus` / `XSync`——合上窗口后立刻重新映射时，合成器可能还在处理我们的 unmap，第一次 `MapRequest` 会被丢，且客户端一旦自认为已映射就不会再发，所以要有第二次请求），`WindowBase.Hide()`/`Show()` 各接一行。证据（真机 `:0`，`xwininfo -id 0x1200002`）：`CloseWindowOption=Hide` 下关窗 → `Map State: IsUnMapped`、`wmctrl -l` 任务栏 0 项、进程存活；托盘 `Activate` / 菜单「启动器」→ `IsViewable`、任务栏 1 项（`screenshots/tray-menu-restored.png` 是恢复后的主窗口）；同一数据目录连做 3 轮「关窗→托盘恢复」全部成功 |
| F92 | **游戏页里所有页面都对鼠标无反应**（content 整片死区）：选中游戏后，Frame 内页面既没有 hover 也没有点击，Tab 也只在左侧导航条里打转；而导航条、`GameSwitcher`、`LauncherConfigView` 里的 tile 全部正常。根因不在我们的代码，而在 Uno 7.0.65 的 `SplitView`：模板的*打开*状态用 Storyboard 把 `LightDismissLayer`（`Fill="Transparent"`，`Grid.ColumnSpan=2` 覆盖整个内容区）设为 `Visible`，*关闭*状态（`ClosedCompactLeft` 等）改用 `VisualState.Setters` 只重设面板几何，不回收它 → 一旦 `NavigationView` 的面板展开过（`PaneDisplayMode=LeftCompact` 下为 `CompactOverlay`），这颗透明矩形就永久留在内容区之上并且可命中，把 Frame 里所有指针事件吃掉；面板项渲染在它之上，所以左侧仍可点。定位手段：在 `/tmp` 的仓库副本里加诊断（遍历视觉树打印 type/name/边界/`Visibility`/`IsHitTestVisible`/`Enabled`/`HitTestVisibility`），在点 (917,68) 的命中链上看到 `Rectangle name=LightDismissLayer 56,0 1144x652 vis=Visible htv=Visible`；把它的 `IsHitTestVisible` 置 false 后同一按钮的 hover 像素立刻由 `srgb(138,167,175)` 变 `srgb(148,174,182)`，确认因果。修法：fork `3faed539`（`SplitView.UpdateLightDismissLayer()`，见 `patches.md` P32），投放后真机点 `安装游戏` 弹出「选择安装路径」对话框（版本 1.0.0、资源 12.05 GB、语音 0.79 GB、可用 458.40 GB） |
| F93 | **视频壁纸一直没真正走 GPU**：旧链路（libvlc vmem + `WriteableBitmap`）每帧软解、三次整帧拷贝、每帧重建纹理，还要把 1080p 压到 1280 边才勉强能看（违反 `R11.13` 的画质口径）。2026-12-14 换成 **mpv render API + 外部 GL 纹理**：`src/Starward.Linux/Video/MpvRenderPlayer.cs` 让 libmpv 直接渲染进我们建的纹理（`MPV_RENDER_API_TYPE_OPENGL`，`hwdec=auto` → 本机 `Using hardware decoding (nvdec).`），`src/Starward.Linux/Video/MpvVideoSurface.cs`（`SKCanvasElement`）每帧把同一张纹理包成 `SKImage` 画进 Skia 帧画布，解码与呈现都不经过 CPU。三个必须记住的坑：① `glTexImage2D` 内部格式 sized `GL_RGBA8`、外部格式 unsized `GL_RGBA`，两者都写 `0x8058` 会 `GL_INVALID_ENUM` → FBO `INCOMPLETE_ATTACHMENT` → mpv 静默进 dumb mode（全黑）；② `SKImage.FromAdoptedTexture` 是接管语义，每帧 `using` 掉等于每帧删掉自己的纹理（第 2 帧起屏幕恒黑），图像必须与纹理同寿命缓存；③ 外部渲染器在 paint 阶段要「当前上下文」，窗口默认帧缓冲对它不是完整 FBO（`glGetString(GL_VERSION)` 返回 NULL），要绑 pbuffer 且 `glXChooseFBConfig` 的每个 config 都试（FBConfig 不匹配时 `glXMakeCurrent` 静默失败），见 `patches.md` P33/P34。证据（真机 `:0`，`XDG_DATA_HOME=/tmp/sw-p10`）：绝区零页壁纸两帧相隔 2 s `compare -metric AE` = 297728（16.9% 变化）、截图 `screenshots/mpv-video-background-zzz.png`；稳态 CPU 由 `/proc/<pid>/stat` 差值算出 **26.5% 单核**、RSS ≈ 1.4 GB；`MaxFrameEdge` 降级已删，纹理按元素设备像素建（1800×978） |
| F94 | **从游戏页返回后，游戏选择页的卡片行整排空白**：只剩模糊背景与底部渠道栏，悬停无处可响应；点一下底部渠道 tab 卡片立刻全部回来。根因是 Uno 与 WinUI 的一处行为差异——`CloseGameInfoGrid()` 把 `ListView_LauncherConfig.SelectedItem = null` 之后 `SelectedIndex` 仍停在旧值（真机探针：`close game info grid (index=0)`，再置空仍打出 `index=0`），于是 `ShowGameInfosIfNoGames()` 再把索引设回同一个 0 时 `SelectionChanged` 不触发，`GameInfos` 一直是 null。修法：`CloseGameInfoGrid()` 里补 `ListView_LauncherConfig.SelectedIndex = -1;`（`src/Starward/Features/GameSelector/LauncherConfigView.xaml.cs`）。证据：修后真机「悬停卡片 → 进游戏页 → 返回」卡片行正常显示。**2026-12-14 追加**：修得不彻底——冷启动后直接进选择页仍会整排空白（同一次会话里点渠道 tab 即恢复），说明除 `SelectionChanged` 之外还有一层：`GridView_GameInfos` 在 `Visibility` 由 `Collapsed` 翻回 `Visible` 的同一拍里换 `ItemsSource` 时容器没有重新生成，属 Uno 的容器回收行为，待单独处理 |
| F96 | **视频壁纸的画面会间歇性损坏**（用户描述为“抽搐”）：约 10–15 % 的帧里壁纸是「同一帧画面被水平错位 + 彩色噪点」，或整窗异常发亮；其余帧完全正常。已排除：GL 错误（`mpv_render_context_render` 后 `glGetError` 40 帧全 0）、渲染目标尺寸抖动（`EnsureTarget` 只在 1536×960 → 1800×978 变过一次）、硬解特有（`hwdec=auto`/`nvdec`/`nvdec-copy`/`no` 四种都一样，软解 CPU 反而涨到 121 %）。现有改动把频率压下来了但没根治：`MpvRenderPlayer` 的在飞图像由“当帧就 Dispose”改成保留 48 帧、绘制后 `GRContext.Flush()`、mpv 帧回调改在 UI 线程合并成一次 `Invalidate`。判断是**纹理生命周期**问题——我们 `glGenTextures` 出来的纹理由 `SKImage.FromAdoptedTexture` 接管，Uno 的合成器却会重放旧的绘制列表，重放到已释放的纹理上就得到驱动复用内存后的花屏/空帧。下一步方向：不再借用裸纹理，改成把 mpv 的帧画进一张我们自己持有、双缓冲的 `SKSurface`，用 `Snapshot()` 交给画布（Skia 自己管引用计数） |
| F95 | **视频壁纸的头几秒只有页面底色，几十秒后才出画**：现象是 mpv 已经在 60 fps 渲染（计数器 `draws=241 renders=240`），屏幕却一直停在透明，过约 20 s 某次重建纹理后突然正常。根因是 **Skia 会按纹理缓存采样结果**——`SKImage.FromAdoptedTexture` 复用同一张 GL 纹理时，画布拿到的永远是第一次采样那一刻的内容（那时纹理还是空的）。修法：`MpvRenderPlayer.TakeFrameImage()` 每帧把 mpv 的渲染目标 **blit 进一张新纹理** 再交给 Skia，目标 FBO 随尺寸复用（每帧 gen/delete 一个是白花的驱动开销）。仍是 GPU→GPU，没有 CPU 往返；实测首帧在页面打开 4 s 内可见，稳态 CPU 由 26.5% 降到 **23.2% 单核**，改窗口大小（960×560 → 纹理 1440×840）后画面自动跟随、无黑屏无拉伸 |
