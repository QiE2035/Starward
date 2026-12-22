# 界面规格：新增与变更部分

> **唯一职责**：Linux 侧**与 Windows 版不同或新增**的页面结构与交互。
> **不负责**：上游页面本身（以上游 XAML 为准，不在此复述）、实现状态（见 `status.md`）、需求口径（见 `requirements.md` R10）。
> 更新时机：界面口径变化时。

配套：`requirements.md` R10（界面分层）、`runtime.md`（运行时能提供什么）。其余沿用 Starward 原有页面结构。

> **当前状态（2026-12-22）**：本文是**目标界面规格**，不是实现清单。§2 运行环境页已接入（F111/F115，N1 🟡）并有隔离真机验证：运行时列表/默认运行时（含系统兜底与自定义 runner）、HUD 与 Proton 日志全局开关、prefix 只读总览与重建清理、诊断命令复制，以及组件源/组件安装/版本启用删除、自定义 runner 管理、托管运行时删除；组件真实网络下载因 GitHub 匿名 API 限流未端到端（F115），protonfixes 默认值、每游戏 HUD 覆盖仍未实现。§5 的包装层与附加程序已接入上游 `GameLauncherSettingDialog` 的「Linux 选项」页（F112，N2 ✅，gamescope/gamemoderun 与自定义包装均已真机启动）；§6 调试 shell 已接入游戏页并完成隔离真机验证（F113，N3 ✅）；§4 运行期区服切换已接入游戏页右侧栏并完成隔离真机验证（F114，N4 ✅）。实际接入状态以 [`status.md`](status.md) 与 [`acceptance-table.md`](acceptance-table.md) 的「Linux 新增界面与接线」为准。

---

## 1. 导航结构

```
NavigationView
├── 游戏列表 / 启动        （原有）
├── 各游戏功能页            （原有）
├── 运行环境              ← 新增，位于「设置」之上
└── 设置                  （原有）
```

## 2. 「运行环境」页（全局，不承载单游戏配置）

| 区块 | 内容 | 交互 |
|---|---|---|
| 运行时列表 | 名称、版本、来源路径、来源类型（Proton / 系统兜底 / 自定义）、`推荐` 标记 | 重新扫描、设为默认、复制诊断命令；托管运行时与自定义 runner 可删除 |
| 默认运行时 | 全局默认 runner | 下拉选择；游戏页可覆盖 |
| 组件源（仅兜底路径显示） | Proton 来源与 DXVK / VKD3D 索引地址 | 保存来源、安装最新版、版本启用/删除；Proton 会话下组件源隐藏 |
| 自定义 runner | 名称、可执行文件、参数 | 添加；游戏启动时参数置于 exe 前 |
| 全局默认值 | HUD 默认开/关、protonfixes 默认开/关、`PROTON_LOG` | 开关；HUD/`PROTON_LOG` 默认关；protonfixes 未做全局开关 |
| 已装 prefix 总览 | `<gameId>`、所用 runner+版本、体积、创建时间 | **只读**；维护操作：重建、清理（二次确认） |
| 诊断 | 版本漂移、runner 路径失效、缺失宿主依赖（如 mangohud 层） | 一键复制可执行命令 |

页面**不出现**：单游戏的区服、启动参数、附加程序、HUD 开关——这些属于游戏页。

## 3. 游戏页新增区块（每游戏）

| 区块 | 字段 | 说明 |
|---|---|---|
| 区服 | 当前 `channel`（官服 1 / B 服 14）、切换按钮 | 见 §4 |
| 运行时 | 使用哪个 prefix/profile、是否覆盖全局默认 runner | 默认 `<gameId>` 单实例 |
| HUD | 开关 + `MANGOHUD_CONFIG` | 默认关；宿主缺层时置灰并提示 |
| 包装层 | `gamescope` / `gamemoderun` / 自定义 argv 前缀 | 与附加程序分开 |
| 附加程序 | 列表：名称、命令、时机（随游戏启动 / 手动）、工作目录 | 见 §5 |
| 启动参数 | 透传给游戏 exe 的参数 | 原有能力 |
| 调试 shell | 按钮 | 见 §6 |

## 4. 区服切换交互

两个入口**并列且文案区分**，避免混淆：

| 选项 | 行为 | 代价 |
|---|---|---|
| **切换区服（运行期）** | 定点修改 `config.ini` 的 `channel` 一行 | 即时生效，不动客户端、不动 prefix |
| **安装 B 服客户端** | 走 `GameInstall`，独立安装目录（`hk4e_bilibili` → `T2S0Gz4Dr2`） | 重新下载一份客户端 |

切换区服的对话框必须显示：

- 当前 `channel` 值 → 目标值；
- 明确写"只改 `channel` 这一行，其余配置保持不变"；
- 若该 prefix 有进程在跑：先要求退出，不做静默改写；
- 官服 → B 服时若检测到缺渠道 SDK：提示走「安装 B 服客户端」补；
- B 服 → 官服：不提示任何清理动作。

实现状态（2026-12-22，F114）：已在 `GameLauncherPage` 右侧栏接入带「官服/B 服」字样的按钮；点击后弹出 `ContentDialog`，展示当前 channel、目标区服下拉、只改 channel 一行的说明、官服 → B 服缺 `sdk_version` 的黄色提示与错误文本。运行中或安装/更新中先提示退出；平台层 `RuntimeChannelSwitch` 校验目标仅 1/14、同 prefix 仍有进程时拒绝，再调 `GameConfigIni.SetChannel` 定点替换并备份（不经过 `Configuration.Ini` 整文件往返重写）。切换成功后 toast 并刷新按钮标签。当前支持 `hk4e`、`hkrpg`、`nap` 的国服/B 服客户端；官服 → B 服缺 SDK 只提示，不阻断，也不自动清理 B → 官服配置。隔离真机验证见 `status.md` F114。

## 5. 附加程序

- 列表项：`名称` / `可执行路径或 argv` / `时机` / `工作目录` / `是否继承游戏 env`。
- 时机两档：
  - `随游戏启动`：**必须在游戏进程出现之后派生**（反作弊校验启动者，抢跑会弄脏链路）；
  - `手动同环境启动`：仅提供按钮，继承同一 prefix env（BetterGI 这类）。
- **包装层不是附加程序**：`gamescope`/`gamemoderun` 改的是游戏自身 argv 外层，放在「包装层」区块。
- **当前落地（F112）**：以上内容位于游戏设置对话框的「Linux 选项」页。包装层下拉为「无 / gamescope / gamemoderun / 自定义」，自定义模式可填 argv 前缀命令；附加程序支持名称、绝对路径、参数、工作目录、时机与继承环境，列表行提供启用、手动启动、删除。配置分别持久化到数据目录的 `game-wrappers.json` 与 `extra-programs.json`。

## 6. 调试 shell

- 按钮位置：游戏页，游戏运行中才可用（否则给"游戏未运行"提示）。
- 行为：以**同一 runner + 同一 env + 同一 prefix**拉起终端（当前 `DebugShell` 按可用终端查找：konsole、gnome-terminal、kgx、alacritty、kitty、foot、xterm），cwd 为游戏目录。
- 不写入任何配置，纯诊断通道。
- **当前落地（F113）**：游戏页右侧栏按钮在游戏已安装/运行等状态显示，未运行时点击提示「游戏未运行」；`GameLaunchService.StartDebugShell` 复用 `DebugShell.Resolve`（补全可执行文件路径）与 `BuildArguments`，并经游戏页确认。`BuildArguments` 先写 `-u NAME` 再写 `KEY=VALUE`（GNU env 不接受选项位于赋值之后）。隔离真机以 `hyg_cn` 验证：Konsole 与 bash 持续运行，cwd 为游戏目录、`STEAM_COMPAT_*` 指向同一 prefix；截图 `screenshots/debug-shell.png`。

## 7. 空状态与错误文案

| 场景 | 文案要点 |
|---|---|
| 未探测到 runner | 指明扫描过的目录 + 建议安装包名（Arch 系给 `dwproton-bin`） |
| runner 路径失效 | 保留条目、标红、给"重新扫描/手动指定" |
| prefix 版本漂移 | 说明现象（启动失败/黑屏）+ 「重建」「继续」 |
| 同 prefix 已有进程 | 提示等待或退出，不静默并发启动 |
| 宿主缺 mangohud 层 | 开关置灰 + 安装提示 |
