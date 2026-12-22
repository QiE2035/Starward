# Starward Linux 移植 · 文档入口

> **唯一职责**：告诉读者“有哪几份文档、各自管什么、先读哪份、术语怎么理解”。
> **不负责**：任何事实、决策与状态本身——那些在下面列出的专项文档里，本文不复述。
> 更新时机：新增/删除/合并文档，或某份文档的职责变化时。

---

## 一句话

把上游 Starward（WinUI3，MIT）**移植**到 Linux（Uno 7 + Skia）：**上游工程本身就是应用工程**（`src/Starward` 改造成 Uno 目标），我们只补平台缝隙，不另设 head 工程。

## 读的顺序

| 顺序 | 读什么 | 想解决什么问题 |
|---|---|---|
| 1 | [`requirements.md`](requirements.md) | 目标、边界、口径、验收标准（**唯一权威**）；`✅` 表示口径已确认，不是实现状态 |
| 2 | [`status.md`](status.md) | 现在做到哪一步、什么能用、卡在哪、下一步做什么；先看 §0「进行中」 |
| 3 | [`porting-ledger.md`](porting-ledger.md) | 上游 23 个功能目录 + 4 个基类，逐个覆盖到哪一步、有哪些例外 |
| 4 | [`acceptance-table.md`](acceptance-table.md) | 从“用户能不能用”的角度，每个功能什么状态；文末列 Linux 新增界面与接线 |
| 5 | 按需 | [`runtime.md`](runtime.md)（运行时/启动）、[`ui-spec.md`](ui-spec.md)（目标界面规格）、[`patches.md`](patches.md)（依赖补丁与平台替代台账） |
| 6 | 按需 | `issues/`（待提交上游的 issue 草稿）、`archive/`（历史快照，**不作依据**） |

## 新会话接手顺序

1. 读 [`status.md`](status.md) §0「进行中」：当前任务、分支与 HEAD、卡点、下一步，以及复现/取证配方。
2. 核对仓库本身，不要只看文档：`git log --oneline -10`、`git status --short`、`./tools/forks.sh verify`；事实索引看 `status.md` §5（编号 `F`）。
3. 动手前确认任务来自用户当前消息，而不是旧摘要；`status.md` §0 的「未收口」是已有工作的记录，不是新授权。
4. 完成后把结果写回 `status.md`（§0 与对应的 `F` 编号，必要时更新阻塞/下一步）。过时的现行内容删除，历史进 `archive/`，不要在新文档里保留“原来是怎样”的叙述。

## 文档职责

| 文件 | 唯一职责 | 明确不负责 | 更新时机 |
|---|---|---|---|
| `README.md`（本文） | 索引、读法、术语、目录结构 | 任何事实与决策 | 文档增删或职责变化 |
| `requirements.md` | 目标、范围、口径、验收、冻结项 | 进度、实现细节 | 口径变化（需用户确认） |
| `status.md` | 当前状态、阻塞、下一步、现行事实索引 | 历史、需求、覆盖率 | 每次实质推进后 |
| `porting-ledger.md` | 上游文件覆盖率与临时实现/例外 | 功能好不好用 | 每纳入/替换/撤销一个上游文件或例外 |
| `acceptance-table.md` | 功能可用性与替代手段；Linux 新增界面与接线 | 移植完成度 | 功能行为变化 |
| `patches.md` | 每处 fork 依赖补丁与平台替代的动机、位置、跟随方式 | 功能设计、一般状态 | 新增或撤销补丁/平台替代 |
| `runtime.md` | 当前运行时的探测/启动/观测与实现状态、仍属目标口径的能力 | 安装/账号/界面 | 运行时行为或实测结论变化 |
| `ui-spec.md` | 目标页面结构与交互规格 | 实现状态 | 界面口径变化 |
| `issues/` | 可直接提交上游的 issue 草稿 | 本仓库的决定或验收结论 | 草稿新增/提交后记链接 |
| `archive/` | 历史快照、旧过程稿、旧版本文档 | **一切现行依据** | 只进不出，不维护 |

**同一事实只写一处**：状态与现行事实进 `status.md`，口径进 `requirements.md`，覆盖率与例外进台账，功能可用性进验收表，补丁细节进 `patches.md`，运行时机制进 `runtime.md`。

## 目录结构

```
docs/linux-port/
  README.md              本文：索引、读法与术语
  requirements.md        需求与口径（唯一权威）
  status.md              当前状态 + 现行事实索引
  porting-ledger.md      上游文件覆盖率与临时实现
  acceptance-table.md    功能可用性 + Linux 新增界面
  runtime.md             运行时与游戏启动
  ui-spec.md             目标界面规格
  patches.md             fork 依赖补丁与平台替代台账
  screenshots/           证据截图（文件名即证据，正文按名引用）
  logs/                  实测日志摘录
  fixtures/              测试夹具样本（UIGF 等）
  issues/                待提交上游的 issue 草稿
  archive/               历史归档：不维护、不作依据
```

仓库根目录另有：`README.md`（仓库入口与 Linux 构建说明）、`AGENTS.md`（项目技术约定）、`nuget.config` + `forks.lock.json` + `tools/forks.sh`（fork 产物锁定、仓库内 feed 与 `.nuget/packages` 缓存）、`packaging/aur/`（三种本地 PKGBUILD：`starward` / `starward-git` / `starward-bin`，当前不发布 AUR）。`docs/` 下除 `linux-port/` 外的文档（上游 README 各语言版、`ThirdParty.md`、`UrlProtocol.md`、`Localization*.md`、`Privacy*.md`）是对上游的参考说明；涉及本 fork 的现状以本目录为准。

## 术语

| 术语 | 含义 |
|---|---|
| 路线 A / 路线 B | A = 上游 `src/Starward/**` 原样编译（2026-12-09 起：上游工程本身即应用工程）；B = 在上游之外手写页面/VM。**只走 A** |
| 平台缝隙 | 上游代码里在 Linux 上不能成立的那一层：托盘、portal、注册表、进程、SDL、uinput、Skia 绘制 |
| 上游（upstream） | 本仓库 `src/Starward/**` 与 `src/Starward.Core/**` 等原始 Windows 实现；来源仓库见根 `README.md` |
| 纳入编译 | 上游文件出现在应用工程的编译输入里（台账第一档） |
| prefix | Wine 前缀；隔离单元 = 一个游戏，位于 `<data>/prefixes/<gameId>` |
| runner | 拉起游戏的东西：dwproton（第一优先且当前唯一实现）、系统 wine、umu-run、自定义（后三者为目标口径） |
| dwproton | 本机 `compatibilitytools.d/dwproton`，Proton 变体；负责前缀、DXVK、盘符、`steam.exe` 启动者 |
| R 编号 | `requirements.md` 的条目编号 |
| P 编号 | `patches.md` 的依赖补丁/平台替代编号 |
| F 编号 | 现行实测事实编号，定义在 `status.md` §5；历史归档里的编号只代表当时 |
| 证据等级 | **本机实测** > **上游源码已读** > **外部转述待验**；文档必须标明 |

## 归档规则

现行文档**不写已被推翻的历史**：废弃方案、迁移前路径、已解决且不再有约束的条目直接删（`git log` 里有），需要保留的过程稿移入 `archive/` 并在顶部标历史快照；`archive/` 只进不出、不维护、不作为任何决定或验收依据，现行文档不引用其条目。issue 草稿在 `issues/`，提交后把链接记进 `patches.md`，不属于归档。
