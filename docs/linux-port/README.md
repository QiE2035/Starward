# Starward Linux 移植 · 文档入口

> **唯一职责**：告诉读者“有哪几份文档、各自管什么、先读哪份、术语怎么理解”。
> **不负责**：任何事实、决策与状态本身 —— 那些散落在下面列出的专项文档里，本文不复述。
> 更新时机：新增/删除/合并文档，或某份文档的职责变化时。

---

## 一句话

把上游 Starward（WinUI3，MIT）**移植**到 Linux（Uno 7 + Skia）：**上游工程本身就是应用工程**（`src/Starward` 改造成 Uno 目标），我们只补平台缝隙，不另设 head 工程。

## 读的顺序

| 顺序 | 读什么 | 想解决什么问题 |
|---|---|---|
| 1 | [`requirements.md`](requirements.md) | 这件事的目标、边界、口径、验收标准是什么（**唯一权威**） |
| 2 | [`status.md`](status.md) | 现在做到哪一步、什么能用、卡在哪、下一步做什么 |
| 3 | [`porting-ledger.md`](porting-ledger.md) | 上游 23 个功能目录 + 4 个基类，逐个覆盖到哪一步 |
| 4 | [`acceptance-table.md`](acceptance-table.md) | 从“用户能不能用”的角度，每个功能什么状态 |
| 5 | 按需 | `runtime.md`（运行时）、`ui-spec.md`（界面）、`patches.md`（补丁台账） |

## 新会话接手顺序

1. 读 [`status.md`](status.md) **§0「进行中」**：当前任务、分支与 HEAD、卡点、下一步、决策点，以及复现/取证配方。
2. 开工前先看仓库本身，别只看这里：`git log --oneline -10`、`git status`、`grep -n "F9" docs/linux-port/status.md`（最新缺陷编号）。
3. 要动的地方若在 `status.md` §0 的「决策点」里，先问，不要自行开工。
4. 做完了把结果写回 `status.md` §0（以及对应的 F 编号）；过时内容**直接删掉**，追溯交给 `git log`，不要在新文档里留「原来是怎样」的叙述。

## 文档职责

| 文件 | 唯一职责 | 明确不负责 | 更新时机 |
|---|---|---|---|
| `README.md` | 索引、术语、目录结构 | 任何事实与决策 | 文档增删或职责变化 |
| `requirements.md` | 目标、范围、口径、验收、冻结项 | 进度、实现细节 | 口径变化（需用户确认） |
| `status.md` | 当前状态、阻塞、下一步 | 历史、需求、决策依据 | 每次实质推进后 |
| `porting-ledger.md` | 上游文件覆盖率与例外 | 功能是否好用 | 每纳入/替换一个上游文件 |
| `acceptance-table.md` | 功能可用性与替代手段 | 移植完成度 | 功能行为变化 |
| `patches.md` | 每处 fork 依赖补丁与平台替代的动机、位置、跟随方式 | 功能设计 | 新增或撤销补丁/平台替代 |
| `runtime.md` | dwproton 路径与兜底 runner 的机制、env/argv、进程观测 | 安装/账号/界面 | 运行时行为或实测结论变化 |
| `ui-spec.md` | 页面结构与交互规格 | 实现状态 | 界面口径变化 |
| `archive/` | 历史过程稿、旧版本文档、变更日志 | **一切现行依据** | 只进不出，不维护 |

**同一事实只写一处**：状态进 `status.md`，口径进 `requirements.md`，覆盖率进台账，功能可用性进验收表。发现重复就合并，不留副本。

## 目录结构

```
docs/linux-port/
  README.md              本文：索引与术语
  requirements.md        需求与口径（唯一权威）
  status.md              当前状态（短，只讲“现在”）
  porting-ledger.md      上游文件覆盖率台账
  acceptance-table.md    功能可用性
  runtime.md             dwproton 运行时与兜底 runner
  ui-spec.md             页面规格
  patches.md             fork 依赖补丁与平台替代台账
  screenshots/           证据截图（文件名即证据，正文按名引用）
  logs/                  实测日志摘录（install / webres）
  fixtures/              测试夹具样本（UIGF 等）
  issues/                待提交上游的 issue 草稿（提交后把链接记进 patches.md）
  archive/               历史归档：不维护、不作为依据
```

仓库根目录另有：`packaging/aur/`（AUR 打包，替代 Windows 的 `publish.cs`，见 `requirements.md` §19）、`forks.lock.json` + `tools/forks.sh`（fork 产物锁定与同步到 `artifacts/forks-feed`）、`nuget.config`（仓库内包缓存与 source mapping）。

## 术语

| 术语 | 含义 |
|---|---|
| 路线 A / 路线 B | A = 上游 `src/Starward/**` 原样编译（2026-12-09 起：以上游工程本身为应用工程）；B = 在上游之外手写页面/VM。**只走 A** |
| 平台缝隙 | 上游代码里无法在 Linux 成立的那一层：托盘、portal、注册表、进程、SDL、uinput、Skia 绘制 |
| 上游（upstream） | 本仓库 `src/Starward/**` 与 `src/Starward.Core/**` 等原始 Windows 实现 |
| 纳入编译 | 上游文件出现在应用工程的编译输入里（台账第一档；2026-12-09 起应用工程就是上游工程） |
| prefix | Wine 前缀，隔离单元 = 一个游戏，位于 `~/.local/share/Starward/prefixes/<gameId>` |
| runner | 拉起游戏的东西：dwproton（第一优先）、系统 wine、umu-run、自定义 |
| dwproton | 本机 `compatibilitytools.d/dwproton`，Proton 变体；负责前缀、DXVK、盘符、`steam.exe` 启动者 |
| P 编号 | `patches.md` 里的依赖补丁编号 |
| F 编号 | 本机实测事实编号，分布在 `status.md`（现行）与 `archive/`（历史） |
| 证据等级 | **本机实测** > **上游源码已读** > **外部转述待验**；文档必须标明 |

## 归档规则

现行文档**不写历史**：被推翻的结论、废弃的方案、迁移前的路径一律删除（`git log` 里有）。`archive/` 只放外部过程稿（issue 复现记录、旧版本文档），同样不作为任何决定或验收的依据，也不被现行文档引用。
