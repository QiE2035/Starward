# 移植台账（上游文件为单位的覆盖率）

> 本表是「移植完成度」的**唯一来源**。`acceptance-table.md` 只回答功能是否可用，不回答移植是否完成。
> 规则见 `porting-policy.md`。状态只有四种：`未纳入编译` → `已纳入编译` → `能运行` → `已验收`。
> 建立于 2026-12-07：当时上游应用层 **0 个文件**纳入编译（只有 `Starward.Core` / `GameInstall` / `Compat` / `Assets` 被原样引用）。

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
