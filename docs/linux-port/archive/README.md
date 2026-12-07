# 归档

> **不维护、不作依据。** 这里的文件只用于追溯“当时为什么这么判断”。现行文档在上一层：`README.md`、`requirements.md`、`status.md`、`porting-ledger.md`、`acceptance-table.md`、`runtime.md`、`ui-spec.md`、`patches.md`。

| 文件 | 原来是什么 | 为什么归档 |
|---|---|---|
| `state-2026-12-07.md` | 旧 `state.md` 全文（状态 + 决策 + 事实 + 缺口 + 变更日志混在一起，467 行 / 75 KB） | 拆成 `status.md` / `requirements.md` / `runtime.md` / `archive/changelog.md` |
| `changelog.md` | 旧 `state.md` §9 及之后追加的全部变更日志 | 历史流水，现行文档只讲“现在” |
| `feature-audit.md` | 23 功能逐项审计（依赖分布、Linux 方案、验收标准） | 依赖与方案表并入 `porting-ledger.md` §2.1 |
| `plan-dwproton-first.md` | dwproton 运行时方案（235 行） | 并入 `runtime.md` |
| `m0-desktop.md` | M0 桌面环境实测（单实例、WebView、MediaPlayer、托盘） | M0 已完成，结论已被现行事实覆盖 |
| `m0-xaml-spike.md` | Uno XAML 编译闸门三轮实验 | 同上 |
| `m0-win2d-probe.md` | Win2D 能力边界探测 | 同上 |

截图证据仍在 `../screenshots/`，未归档；归档文档里的旧路径（不带 `screenshots/` 前缀）不再修正。
