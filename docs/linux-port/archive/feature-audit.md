# Starward Linux · 功能面审计（23 个功能目录 + 4 个基类文件）

> **历史快照（截至 2026-12-06）· 已过时，不作为实施/验收依据；现行文档见 [../README.md](../README.md)。**
>
> 本文保留当时审计原文，未按现行结论改写；表中“已完成/待做”、方案与路径均指当时状态，不代表现状。

审计对象：`src/Starward/Features/`（23 个目录 + 4 个顶层文件）。
方法：逐目录扫描 Windows 专有 API 引用点，给出 Linux 方案与验收标准。
数据截至 2026-12-06，仓库 `feat/linux-uno`。

工作量口径：S ≤ 2 天，M ≤ 1 周，L > 1 周（单人，不含上游阻塞）。

---

## 0. 全项目共性闸门（先于任何单页）

| 闸门 | 规模 | 结论 |
|---|---|---|
| **WebView2** | **183 处**，分布在 Gacha(25)、GameRecord(52)、Passport(30)、Update(26)、GameLauncher(21)、GameInstall(17)、ViewHost(12) | **第一优先**。~~子窗口固定尺寸~~ 已在 Uno 7.0.65 复测排除（F20）；真正要解决的是 NVIDIA DMABUF 白屏（已由启动自重启规避，F26）与 `WebResourceRequested` 缺口（改回环 HTTP 供内容） |
| **Win2D / Canvas** | ~200 处，Codec(33+23)、Widget(33+28)、Screenshot(31+14)、Background(11)、GameSetting(6+5) | 用 SkiaSharp 等价替代；只实现实际用到的 effect。**Screenshot 采集已用 XDG portal 打通**（F27），Codec 缩略图/裁剪已完成 |
| **Vanara.PInvoke** | 分散在 Overlay(3)、Screenshot(7)、Setting(4)、Codec(1)、GameSelector(1)、UrlProtocol(1) 等 | 逐点换成 libc / XDG / portal，不留 P/Invoke 壳 |
| **DispatcherQueue** | ~30 处 | Uno 有 `DispatcherQueue`，改名即可 |

结论：**WebView2 和 Win2D 是两个总闸门**，其余都是点状替换。

---

## 1. 逐功能审计

| # | 功能 | 文件 | 主要 Windows 依赖 | Linux 方案 | 验收标准 | 量 |
|---|---|---|---|---|---|---|
| 1 | Background | 14 | CanvasDevice(11)、DispatcherQueue | SkiaSharp `RuntimeEffect` 做模糊/着色 | 首页背景与 Win 版观感一致，无 60fps 掉帧 | M |
| 2 | CloudGame | 3 | WebView2(1) | 同 WebView 修复后复用 | 云游戏页可加载、可输入 | S |
| 3 | Codec | 8 | CanvasBitmap(33)、CanvasDevice(23)、ComputeSharp(9) | 重写为 SkiaSharp；三个 effect（HDR10Gamma/SrgbGamma/UhdrGainmap）改用 `ColorFilter`+`RuntimeEffect` | **缩略图与裁剪已完成**（`Starward.Linux/Imaging`，10 单测）；截图与 HDR 仍待 | L |
| 4 | Database | 3 | ApplicationData(1) | 换 `LinuxPathService`（已完成） | 数据库落在 XDG 目录并可迁移 | S |
| 5 | Gacha | 40 | WebView2(25)、Vanara(2) | WebView 修复后复用；抽卡记录导出路径改 POSIX | 祈愿记录可抓、可导出 | M |
| 6 | GameAccount | 5 | —（已由 `WineAccountRegistry` 覆盖） | 现有实现 | 官服/B服账号快照互不干扰 | S ✅ |
| 7 | GameInstall | 12 | WebView2(17) | 复用 Sophon；WebView 用于安装页 | 能装、能更、增量可用 | M |
| 8 | GameLauncher | 23 | WebView2(21)、DispatcherQueue(10)、Vanara(2) | 核心重写中；WebView 用于公告/活动 | 点启动→进登录界面→进度与退出正确 | L |
| 9 | GamepadControl | 3 | DispatcherQueue、Canvas、Vanara(1) | `Silk.NET.SDL` | 手柄能识别、按键映射生效 | M |
| 10 | GameRecord | 47 | **WebView2(52)** | 报表页依赖 WebView；重型功能 | 战绩页数据与图表完整 | L |
| 11 | GameSelector | 22 | Vanara(1) | 直接可用（注册表探测换现有实现） | 游戏列表自动发现正确 | S |
| 12 | GameSetting | 7 | Canvas(6+5)、Microsoft.Graphics.Display(2) | SkiaSharp + `XdgOutput`/RandR 读分辨率 | 分辨率/画质设置能读写 | M |
| 13 | Overlay | 4 | Vanara(3)、DispatcherQueue | **功能缺失**：游戏内网页覆盖层在 Linux 无等价实现（需 D3D hook + 输入重定向）；Starward 自身不做注入 | 验收表标注"缺失 + 替代手段（gamescope/MangoHud 仅帧率叠加）"，不冒充等价 | — |
| 14 | Passport | 6 | **WebView2(30)** | WebView 修复后复用（登录/扫码） | 米游社登录、扫码可用 | M |
| 15 | PlayTime | 14 | Windows.UI.Color(5) | `Color` 改名 | 时长统计与图表正常 | S |
| 16 | RPC | 3 | — | 直接可用（Unix socket） | 单实例与进程间通信正常 | S ✅ |
| 17 | Screenshot | 23 | CanvasBitmap(31)、CanvasDevice(14)、Vanara(7)、DispatcherQueue(5) | 采集走 portal `Screenshot`；处理走 SkiaSharp | 能截、能看、能批转 | L |
| 18 | SelfQuery | 4 | — | **已移植**：复用上游 `Starward.Core.SelfQuery.SelfQueryClient`（纯 HTTP），本层只做入库与统计 | 三游戏读数、同步、收支汇总正常 | S ✅ |
| 19 | Setting | 25 | Vanara(4)、Canvas(2+2)、Windows.UI.Core | 设置项逐条换；自启换 `~/.config/autostart/*.desktop` | 所有设置项在 Linux 有意义或明确置灰 | M |
| 20 | Update | 9 | WebView2(26)、ApplicationData | AUR 版本对比 + 提示；WebView 显示更新页 | 提示准确，不误报 | S |
| 21 | UrlProtocol | 3 | Vanara(1) | 写 `.desktop` + `mimeapps.list`（**不调 `xdg-mime`**） | `hoyoplay://` 能唤起本应用 | S |
| 22 | ViewHost | 18 | WebView2(12)、Vanara(2)、H.NotifyIcon(1)、ApplicationData | 托盘换现有 SNI ✅；**多视图已落地**（`SecondaryWindow`，独立窗口内同页同参数）；WebView 部分换修复版 | 主窗口/托盘/多视图正常 | M |
| 23 | Widget | 21 | CanvasDevice(33)、CanvasBitmap(28)、Windows.UI.Text(2) | 完全用 SkiaSharp 重画（卡片渲染） | 桌面小组件图与 Win 版一致 | L |
| 24 | 顶层：`PageBase` / `WindowBase` / `ContentDialogBase` / `GameFeatureConfig` | 4 | WinUI 类型 | Uno 化（已部分完成） | 页面基类行为一致 | S |

---

## 2. 功能缺失 / 平台不等价清单（必须在验收表里显式标注）

| 项 | 原因 | 替代 |
|---|---|---|
| 游戏内 Overlay（网页覆盖层） | 需 D3D hook + 输入重定向，Wine 下无等价层 | **功能缺失**。gamescope / MangoHud 只叠加帧率信息，不是等价物 |
| HDR 直通 | 依赖合成器色彩管理 | 由 compositor/gamescope 决定，只做色彩转换不偏色 |

## 3. 未覆盖的 Starward/AAGL 缺口

| 缺口 | 出处 | 处置 |
|---|---|---|
| 文件校验/修复 | AAGL `repair` | 进矩阵，M2 后补 |
| 语音包管理 | AAGL `VoicePack`；Starward 仅 `HoYoPlay/GameConfig.cs` 有字段无 UI | 进矩阵，M2 后补 |
| 安装目录迁移 | AAGL `move_files` | 待查 Starward 是否有对应，缺则补 |

## 4. 结论

- **可立刻做**：1/4/6/11/15/16/18/21/24 共 9 项，不需要等上游。
- **卡在 WebView**：2/5/7/8/10/14/20/22 共 8 项 —— **fork WebView 是全局第一优先**（主线见 `plan-dwproton-first.md` 5.5）。
- **卡在 Skia 重写**：3/12/17/23 + Background 共 5 项 —— 工程量集中区。
- **功能缺失**：Overlay（网页覆盖层）、HDR 直通。

## 5. 本表之外的新增能力（Linux 独有，不计入上面的功能面清单）

| 能力 | 落点 | 依据 |
|---|---|---|
| 区服切换（改 `channel` 一行） | 游戏页 | `AGENTS.md` prefix 模型、`plan-dwproton-first.md` 4.6 |
| 「运行环境」页 | 导航，设置之上 | `ui-spec.md` §2 |
| 附加程序（两档时机） | 游戏页 | `ui-spec.md` §5 |
| 调试 shell（同 env） | 游戏页按钮 | `ui-spec.md` §6 |
| HUD 透传（`MANGOHUD`） | 游戏页开关 | 宿主 Vulkan 隐式层 |

这些是"移植过程中长出来的新东西"，验收时单独列，不混进原功能面的通过率。
