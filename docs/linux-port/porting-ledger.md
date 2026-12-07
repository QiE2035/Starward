# 移植台账（以上游文件为单位的覆盖率）

> **唯一职责**：回答“上游的哪个文件已经纳入编译、能跑、验收过”，以及“哪些地方用了临时实现、为什么、什么时候能回退”。
> **不负责**：功能好不好用（见 `acceptance-table.md`）、需求口径（见 `requirements.md`）、补丁细节（见 `patches.md`）。
> 更新时机：每纳入一个上游文件、每新增/撤销一条临时实现。

状态只有四档：`未纳入编译` → `已纳入编译` → `能运行` → `已验收`。**只有本表能写“移植完成”。**

建立于 2026-12-07：当时上游应用层 **0 个文件**纳入编译（只有 `Starward.Core` / `GameInstall` / `Compat` / `Assets` 被原样引用）。
口径依据：`requirements.md` 的 R3 组（路线 A）与 R5 组（验收三档）。

## 1. 基类（4）

| 上游文件 | 状态 | 说明 |
|---|---|---|
| `src/Starward/Features/PageBase.cs` | 未纳入编译 | |
| `src/Starward/Features/WindowBase.cs` | 未纳入编译 | |
| `src/Starward/Features/ContentDialogBase.cs` | 未纳入编译 | |
| `src/Starward/Features/GameFeatureConfig.cs` | 未纳入编译 | |

## 2. 功能目录（23）

| 功能目录 | .cs | .xaml | 行数 | 纳入编译 | 例外 |
|---|---|---|---|---|---|
| Background | 9 | 5 | 3063 | 未纳入编译 | — |
| CloudGame | 2 | 1 | 313 | 未纳入编译 | — |
| Codec | 8 | 0 | 2207 | 未纳入编译 | — |
| Database | 3 | 0 | 1454 | 未纳入编译 | — |
| Gacha | 32 | 8 | 8866 | 未纳入编译 | — |
| GameAccount | 4 | 1 | 625 | 未纳入编译 | — |
| GameInstall | 8 | 4 | 2472 | 未纳入编译 | — |
| GameLauncher | 15 | 8 | 5793 | 未纳入编译 | — |
| GamepadControl | 2 | 1 | 1430 | 未纳入编译 | — |
| GameRecord | 31 | 16 | 15675 | 未纳入编译 | — |
| GameSelector | 15 | 7 | 4770 | 未纳入编译 | — |
| GameSetting | 5 | 2 | 1650 | 未纳入编译 | — |
| Overlay | 3 | 1 | 359 | 未纳入编译 | — |
| Passport | 5 | 1 | 1600 | 未纳入编译 | — |
| PlayTime | 12 | 2 | 2484 | 未纳入编译 | — |
| RPC | 3 | 0 | 305 | 未纳入编译 | — |
| Screenshot | 16 | 7 | 8439 | 未纳入编译 | — |
| SelfQuery | 3 | 1 | 1492 | 未纳入编译 | — |
| Setting | 14 | 11 | 4019 | 未纳入编译 | — |
| Update | 8 | 1 | 2376 | 未纳入编译 | — |
| UrlProtocol | 2 | 1 | 213 | 未纳入编译 | — |
| ViewHost | 12 | 6 | 2172 | 未纳入编译 | — |
| Widget | 20 | 1 | 5381 | 未纳入编译 | — |

## 2.1 每个目录的 Windows 依赖与 Linux 方案

下表由 2026-12-07 的功能面审计整理而来，数字为当时统计；口径依据 `requirements.md` R11。

| 依赖 | 规模 | 分布 | Linux 方案 |
|---|---|---|---|
| `WebView2` | 183 处 | Gacha 25、GameRecord 52、Passport 30、Update 26、GameLauncher 21、GameInstall 17、ViewHost 12 | 保留 WebView（Uno X11 provider + P1–P10 补丁）；登录类冻结 |
| Win2D / Canvas | ~200 处 | Codec、Widget、Screenshot、Background、GameSetting | SkiaSharp 自绘，只实现实际用到的 effect |
| `Vanara.PInvoke` | 分散 | Overlay 3、Screenshot 7、Setting 4、Codec 1、GameSelector 1、UrlProtocol 1 | 逐点换 libc / XDG / portal，不留 P/Invoke 壳 |
| `DispatcherQueue` | ~30 处 | 多个页面 | Uno 有同名 API，改名即可 |
| `Microsoft.UI.Windowing` | 22 文件 | 多窗口、标题栏 | Uno `AppWindow` 等价物 |
| `Windows.Storage` | 22 文件 | 路径、文件句柄 | `LinuxPathService` + `System.IO` |

逐目录要点（完整表在归档文件里）：

| 功能 | Linux 关键动作 |
|---|---|
| Background | SkiaSharp `RuntimeEffect` 做模糊/着色 |
| CloudGame | 只开官方网页版 |
| Codec | 重写为 SkiaSharp；三个 HDR effect 用 `ColorFilter` + `RuntimeEffect` |
| Database | 换 `LinuxPathService`（已完成） |
| Gacha | WebView 相关冻结；本地记录/统计/图已可用 |
| GameAccount | 已由 `WineAccountRegistry` 覆盖 |
| GameInstall | 复用上游 Sophon 安装栈 |
| GameLauncher | WebView 公告、进程观测、切服定点替换 |
| GamepadControl | `Silk.NET.SDL` + evdev 解码 + uinput 输出 |
| GameRecord | 报表依赖 WebView；冻结 |
| GameSelector | 注册表/目录探测换现有实现 |
| GameSetting | SkiaSharp + 读写 `user.reg` 的 DWORD/JSON |
| Overlay | **平台缺失**（游戏内网页覆盖层无等价实现） |
| Passport | 冻结（WebKitGTK 能力缺口） |
| PlayTime | `Color` 改名，其余纯逻辑 |
| RPC | Unix socket |
| Screenshot | 采集走 portal，处理走 SkiaSharp |
| SelfQuery | 纯 HTTP + 本地入库（已完成） |
| Setting | 逐项换；自启写 `~/.config/autostart/*.desktop` |
| Update | AUR RPC 版本对比 + 提示 |
| UrlProtocol | 写 `.desktop` + `mimeapps.list` |
| ViewHost | 托盘 SNI + DBusMenu；多窗口 `SecondaryWindow` |
| Widget | 全 SkiaSharp 重画卡片 |

## 3. 例外表（临时实现）

| 上游位置 | 做不动的具体原因 | 临时实现 | 回退条件 | 状态 |
|---|---|---|---|---|
| `Features/Passport/HypLoginWindow.xaml(.cs)` | WebKitGTK 无法在同一 URL 内替换响应，页面 origin 必变，HYP 登录页的同源 API 调用随之失效（证据：`webkitgtk-issue.md`） | `src/Starward.LinuxApp/Pages/HypLoginPage.xaml(.cs)` | WebKitGTK 提供响应替换能力，或改用原生 HYP 客户端后由该客户端承担 | 临时 |
| `Features/Overlay/*` | Linux 无游戏内网页覆盖层等价实现（gamescope/MangoHud 只是帧率叠加） | 无 | 平台出现等价能力 | 平台缺失（已在验收表 🚫） |
| `Features/Codec/*`（Win2D 绘制部分） | Win2D 为 Windows 专属 | `src/Starward.Linux/Imaging/*`（SkiaSharp） | 无（绘制后端替换属长期方案，须按文件登记替换明细） | 临时 |
| `Features/Screenshot/*`（Win2D 绘制部分） | 同上 | `src/Starward.Linux/Imaging/*` | 同上 | 临时 |

## 4. 现有临时页面清单（路线 B 产物，只用于验证平台层）

| 我们手写的页面 | 对应的上游功能 | 处置 |
|---|---|---|
| `Pages/LauncherPage.xaml(.cs)` | `Features/GameLauncher` | 待上游页面替换 |
| `Pages/GachaPage.xaml(.cs)` | `Features/Gacha` | 待上游页面替换 |
| `Pages/GameRecordPage.xaml(.cs)` | `Features/GameRecord` | 待上游页面替换（登录搁置期间保留只读角色/便笺） |
| `Pages/SettingsPage.xaml(.cs)` | `Features/Setting` | 待上游页面替换 |
| `Pages/NoticesPage.xaml(.cs)` | `Features/GameLauncher`（公告面板） | 待上游页面替换 |
| `Pages/SelfQueryPage.xaml(.cs)` | `Features/SelfQuery` | 待上游页面替换 |
| `Pages/HypLoginPage.xaml(.cs)` | `Features/Passport` | 例外表第 1 行，登录搁置期间冻结 |
| `Pages/WebViewProbePage.xaml(.cs)` | 无（探针） | 保留为诊断工具 |
| `Pages/EnvironmentPage.xaml(.cs)` | `Features/Setting`（运行环境区） | 待上游页面替换 |
