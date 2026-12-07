# 移植路线与硬性约束（路线 A）

> 立此文件的原因：2026-12-07 复盘发现，本轮工作把「移植上游 `src/Starward` 的应用层」执行成了「用 `Starward.Core` 重写一个启动器」——上游约 54,800 行应用层代码（23 个功能目录 + 88 个 XAML）一行未纳入编译，界面全部手写。这是偏离既定路线，不是新方案。
> 本文件是**约束**，不是建议。后续任何改动与本文件冲突时，以本文件为准；确需偏离必须按第 4 节登记。

## 1. 路线定义

**路线 A（唯一执行路线）**：把上游 `src/Starward/**`（`Features/` 全部功能目录、4 个基类、`.xaml` 与资源）**原样纳入 Uno head 的编译**，通过平台缝隙层与条件编译让它构建、运行、验收。
**路线 B（禁止）**：在上游之外手写页面/视图模型来“实现同一个功能”。它会让移植永远追不上上游，已被否决。

判据一句话：**功能是否由上游代码执行**。若某个功能的界面与流程是我们的代码在执行、上游文件未参与编译，那就不是移植。

## 2. 允许的改动范围（缝隙层）

只允许改“平台缝隙”，不允许改业务：

| 允许 | 位置 | 例子 |
|---|---|---|
| 条件编译 / 平台分支 | 上游文件内 `#if WINDOWS` 或 `partial` 分部实现 | `Microsoft.UI.Windowing` → Uno `AppWindow` |
| 平台实现替换 | `src/Starward.Linux` | 托盘（Tmds D-Bus）、单实例（D-Bus 重定向）、注册表（wine `user.reg`）、进程观测（`/proc`）、手柄（Silk.NET.SDL）、uinput |
| 绘制后端替换 | `Starward.Linux` 的 Skia 实现 | `Microsoft.Graphics.Canvas`（Win2D）25 个文件 → SkiaSharp |
| 资源/字体 | 资源字典、`Assets` | 字体回退、图标 |

不允许：在上游之外重写同一个页面、重写同一段业务流程、用“新页面 + 新 VM”替代上游的 XAML + code-behind。

## 3. 已验证的事实（决定 A 可行性的依据）

- 上游 app 目标框架 `net11.0-windows10.0.26100.0`；WinUI 3 XAML 88 个文件，其中 **75 个用 `x:Bind`**（Uno 支持，需逐项验证边界）。
- **XAML 里没有 Win2D 画布控件**（`CanvasControl`/`CanvasAnimatedControl` 0 处）：Win2D 全部在 25 个 code-behind 文件里调用，可整体替换为 SkiaSharp，不影响 XAML。
- Windows 专属依赖分布：`Vanara.*` 34 文件、`Microsoft.Graphics.Canvas` 25、`Microsoft.UI.Windowing` 22、`Windows.Storage` 22、`Microsoft.Windows.AppLifecycle` 5、`ComputeSharp` 3、`H.NotifyIcon`/`WinRT.Interop`/`System.Drawing` 各 1。
- `Starward.Core`、`Starward.GameInstall`、`Starward.Compat`、`Starward.Assets` 在 Linux 上 0 错构建，已原样引用。

## 4. 例外登记（唯一合法偏离方式）

任何“必须先用我们自己的代码顶上”的情况，都必须写进 `docs/linux-port/porting-ledger.md` 的**例外表**，包含：

1. 上游文件路径与它做不动的具体原因（平台能力缺失，附证据）；
2. 临时实现的代码位置与范围；
3. 回退条件（什么条件下必须删掉临时实现、改用上游代码）；
4. 状态：`临时` / `已回退上游`。

未登记的偏离视为缺陷，不算完成。

## 5. 验收口径（替换原有打勾方式）

- 以**上游文件为单位**统计覆盖率，三个层次：`已纳入编译` → `能运行` → `已验收（功能面等价）`。
- `acceptance-table.md` 只回答“这个功能在 Linux 上是否可用”，**不再回答“移植完成度”**；完成度唯一来源是 `porting-ledger.md`。
- 每个功能结项时，ledger 里必须写明：该功能的上游文件清单、改动点（缝隙层/条件编译/替换）、以及是否有例外。

## 6. 现有手写页面的处置

`src/Starward.LinuxApp/Pages/*`（启动器、抽卡、战绩、设置、公告、HYP 登录、自助查询、运行环境）是路线 B 的产物，降级为**临时验证壳**：

- 保留，用于验证平台层（托盘、portal、注册表、SDL、uinput、Skia、WebView 供给）；
- 不新增功能，不再扩展；
- 每个功能被上游页面替换后，对应临时页删除或折叠为探针入口；
- 替换顺序按风险从低到高，先做**单页面、无 Win2D、依赖少**的功能（GameSetting 类）验证 Uno 吃上游 XAML 的真实难度。
