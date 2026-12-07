# 运行时：dwproton 第一优先与兜底 runner

> **唯一职责**：讲清楚“怎么把游戏拉起来”——runner 抽象、Proton 会话环境、进程观测、前缀元数据、退出与时长、兜底路径。
> **不负责**：功能验收（见 `acceptance-table.md`）、界面结构（见 `ui-spec.md`）、补丁台账（见 `patches.md`）。
> 更新时机：运行时行为、env/argv 规格、实测结论变化时。

最后更新：2026-12-07。

---

## 1. 分工口径

**dwproton 第一优先，且是唯一必须保证跑通的运行时**；系统 wine / umu-run / 自定义 runner 一律保留为兜底，不删、不降级。

Proton 负责：前缀创建、DXVK/VKD3D 落盘、盘符（`c:`→`drive_c`、`z:`→`/`）、`steam.exe` 作为启动者（反作弊的第二关靠它）。
我们负责：构造 env、拉进程、进程观测、注册表/账号读写、HUD 透传、界面。

**HUD 不是 Proton 能力**：`MANGOHUD` / `MANGOHUD_CONFIG` 只是传给宿主 MangoHud 的 Vulkan 隐式层，默认关闭。

**退出码不可依赖**：`proton run` 异步、退出码恒 0、不回传子进程 stdout。一切按进程观测判定。

## 2. runner 抽象

```
IRunner
├── ProtonRunner   （第一优先：dwproton / 任何 Proton 变体）
├── WineRunner     （兜底：系统 wine / wine-tkg / Bottles）
└── CustomRunner   （用户给 argv 模板，按关键字替换）
```

`ProtonRuntime { Id, DisplayName, Path, Version, Source, IsRecommended }`，落盘 `<data>/runtimes.json`，启动前校验路径仍存在。

探测顺序：`/usr/share/steam/compatibilitytools.d/*` → `~/.local/share/Steam/compatibilitytools.d/*` → `~/.steam/{steam,root}/compatibilitytools.d/*` → `steamapps/common/Proton*`。
判定 Proton 类：同时存在可执行 `proton` 与 `files/`；版本取 `version` 文件第二个字段（本机 `dwproton-11.0-18`）。`SteamLinuxRuntime*` 无 `proton`，自动排除。

**探测优先用系统包**（本机 `dwproton-bin 1:11.0_18-1`），路径与版本记录用于诊断与漂移告警。

**应用内另有一套环境管理（TODO，见 `requirements.md` R4.6/R4.8）**：runner 与 DXVK/VKD3D 组件支持应用内下载、安装、版本选择、删除，落在 `<data>/runtimes/` 与 `<data>/components/`，参考 AAGL 的组件管理。优先级排在 dwproton 直连路径与上游应用层接入之后；dwproton 仍是第一优先运行时。

## 3. Proton 会话环境

| 变量 | 必填 | 值 |
|---|---|---|
| `STEAM_COMPAT_DATA_PATH` | ✅ | `<data>/prefixes/<gameId>` |
| `STEAM_COMPAT_CLIENT_INSTALL_PATH` | ✅ | 可指向空目录 |
| `STEAM_COMPAT_INSTALL_PATH` | ✅ | 游戏安装目录 |
| `STEAM_COMPAT_APP_ID` | ✅ | 固定占位值；已验证它对 hk4e/hkrpg/nap 的 protonfixes 分支无命中 |
| `UMU_ID` | ❌ 默认不设 | 设了会切到 `umu.exe` 分支（除非同时 `UMU_USE_STEAM=1`），启动者不再是 `steam.exe` |
| `MANGOHUD` / `MANGOHUD_CONFIG` | ⬜ 默认关 | HUD 开关开启时透传 |
| `PROTON_LOG=1` | ⬜ 诊断 | 按需 |
| `WINEDLLOVERRIDES` | ❌ | 默认不设 |

protonfixes 默认关（不设 `UMU_ID`）；缺条件时它只打印 `WARN: Skipping fix execution...`，对前缀零副作用。需要 per-game fix 时在高级设置里显式开。

## 4. 启动

```
argv: <runtime>/proton waitforexitandrun <gameDir>/<exe>
cwd : 游戏安装目录
env : 上表 + 可选 HUD / 诊断
```

一律用 `ProcessStartInfo.ArgumentList`，不拼字符串、不经 shell。
用户自定义的 `pre` 层（gamescope / gamemoderun / 脚本）与 `post` 层（调试 shell，继承同一环境）就绪——这就是“调试 shell”与“同环境辅助程序”的正解，不需要另做两套功能。

`proton run` 会提前返回，**`proton waitforexitandrun` 才常驻**；我们用后者。

## 5. 进程观测

- 退出码恒 0，**不读**。
- 观测 `/proc`：Proton 导出的 `WINEPREFIX` **带尾斜杠**（`.../pfx/`），比对前缀前必须 `TrimEnd('/')`。
- 新前缀里第一个出现的进程是 `wineboot.exe`，不是游戏；“启动成功”必须用谓词匹配游戏 exe，否则会把前缀初始化误判成已启动。
- 进程名可能被内核截断（15 字符），匹配按键名前缀。
- 时长 = 首个游戏进程出现 → 最后消失；跨日切分按 `PlayTimeDayStartHour`（默认 4，米哈游每日 04:00 重置）。
- **启动前必须检测同 prefix 是否已有进程组**：已有游戏在跑时反作弊可能不放行，提示或等待，不做静默并发启动。

## 6. 前缀元数据

```
<data>/prefixes/<gameId>/
├── pfx/
└── starward-prefix.json    # { runnerId, runnerVersion, createdBy, gameId, profile, createdAt }
```

目录名不带区服（区服不是隔离维度）。同一游戏要多套组件组合时用命名 profile：`prefixes/<gameId>@<profile>`。
启动前比对 `runnerVersion`，不匹配明确报错并给“重建 / 继续”选项——wine 前缀版本漂移表现为启动失败或黑屏，必须翻译成人话。

## 7. 区服切换（运行期）

- **核心动作只有一个**：把 `<installDir>/config.ini` 的 `channel` 改成目标渠道（官服 `1` / B 服 `14`），**只改这一行**。
- **不经过** `GameConfigIni` / `Configuration.Ini` 往返重写：`SetGameConfigIniAsync` 里的 `AppendIfNotEmpty` 会丢空值键（如 `downloading_mode=`）并重排键序，它属安装收尾路径。
- 官服 → B 服：缺渠道 SDK 时走 Starward 现成的 B 服客户端安装能力（`hk4e_bilibili` → `T2S0Gz4Dr2`）；B 服 → 官服：无需清理。
- **不动 prefix**：客户端与账号目录复用同一个。
- 与上游模型的分工：`LauncherConfig.Channel/SubChannel` 是“装哪个渠道包”的静态标识，`Region` 只分国服/国际服；运行期改 `channel` 是新增能力，与“安装 B 服客户端”是两条路线，UI 上分开表述。

## 8. 兜底 runner

排在第一优先路径跑通之后，不删不降级：

| runner | 启动方式 | 适用 |
|---|---|---|
| 系统 wine | `wine <exe>`，env 只给 `WINEPREFIX` | 无 Proton 环境、轻量依赖 |
| umu-run | `umu-run <exe>`（`GAMEID` 决定 fix） | Steam Runtime 容器化 |
| 自定义 | 用户 argv 模板 + 关键字替换 | 实验性 / 发行版特例 |

兜底路径下 DXVK 需自备，盘符与 `steam.exe` 启动者由 wine 自带 `wineboot` 承担；反作弊可达性不承诺。

## 9. 里程碑影响

- dwproton 路径跑通后，原计划的 “WineRunner + 组件管理（M3）” 不作为前置，降级为兜底补齐。
- `SteamLinuxRuntime` 容器不在第一优先路径内。

## 10. 现行实测事实

| # | 事实 |
|---|---|
| F1 | 最小 env 四个变量即可，`proton run` rc=0 |
| F2/F19 | 首建 prefix 266 MB（纯 wine）/ 333 MB（含 protonfixes 组件）；E2E 用例里 328 MB |
| F3/F4 | DXVK/VKD3D 由 Proton 落盘；盘符 `c:`/`z:` 如预期 |
| F8 | `proton` 默认分支 argv = `[wine, "c:\\windows\\system32\\steam.exe"] + sys.argv[2:]`；有 `UMU_ID` 且 `UMU_USE_STEAM != "1"` 才走 `umu.exe` |
| F9/F24 | `proton run` 提前返回、rc 恒 0；`waitforexitandrun` 常驻 |
| F10 | 无 `UMU_ID` 时 protonfixes 只 WARN，零副作用 |
| F11 | HUD 来自宿主隐式层，dwproton 目录内无 mangohud 文件 |
| F12 | `dwproton-bin` 许可 BSD-2/LGPL-2.1/Zlib/MIT/MPL → 无 GPL 传染，Starward 保持 MIT |
| F17/F23 | 真实拉起原神过反作弊：`proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643；冷启动 4–8 s |
| F18 | B 服渠道 SDK 是 CEF 4.1.8，隐私弹窗由 CEF 绘制，EIS/uinput 都打不进该弹窗（`Enter` 亦无效） |
| F25 | 新前缀首个进程是 `wineboot.exe`，判定必须匹配游戏 exe |
