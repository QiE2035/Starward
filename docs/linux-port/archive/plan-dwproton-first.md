# 方案变动：dwproton 作为第一优先运行时

> **历史快照（截至 2026-12-06）· 已过时，不作为实施/验收依据；现行文档见 [../README.md](../README.md)。**
>
> 本文保留当时方案与实测原文，未按现行结论改写；“现状/待做/工期/下一版”等均为当时视角，实施口径以现行 `requirements.md` / `runtime.md` 为准。

> 对齐口径：**dwproton 是"最优先支持"，不是"唯一支持"**。wine-staging / umu-launcher / winetricks 不再作为第一方路径的依赖，但 an-anime-team 那一套组件管理能力（多 runner、组件版本、盘符、前缀生命周期）**保留**，降级为兜底/可选路径。
>
> 分支 `feat/linux-uno` ｜ 2026-12-06 ｜ 技术结论均本机实测

---

## 0. 一句话

运行时层从"必须先把组件装齐才能启动"变成**两层支持**：

- **第一优先（默认路径）**：系统已有 dwproton，我们只做 **环境构造 + 进程监督**，不写任何组件管理。
- **兜底路径（可选）**：非 Proton 的 wine、其它 Proton 变体、用户自定义 runner —— 这时才启用前缀生命周期、组件（DXVK/VKD3D）管理、盘符映射等 AAGL 同构能力。

判据是"能不能少写代码"，不是"能不能删功能"。

---

## 1. 决定性机制（读源码确认）

`/usr/share/steam/compatibilitytools.d/dwproton/proton`（Python）里 `run()` 的 argv 三条分支（`proton:2546-2568`）：

```python
elif "UMU_ID" in os.environ and os.environ.get("UMU_USE_STEAM", "0") != "1":
    ... argv = [wine, "c:\\windows\\system32\\umu.exe"]      # umu 路径
else:
    ... argv = [wine, "c:\\windows\\system32\\steam.exe"]    # 默认路径
rc = self.run_proc(adverb + argv + sys.argv[2:] + self.cmdlineappend)
```

1. 默认路径下**游戏由 `steam.exe` 拉起** → 这是"天然满足启动者校验"的技术基础。
2. **不设 `UMU_ID` 就不走 umu 分支**（精确条件：`"UMU_ID" in os.environ and os.environ.get("UMU_USE_STEAM","0") != "1"`；即设了 `UMU_ID` 但同时 `UMU_USE_STEAM=1` 时仍走 `steam.exe` 分支）→ 第一方路径不需要 umu-launcher。
3. `steam.exe` / `wdfldr.sys` 是 Proton 自带（`files/lib/wine/x86_64-windows/`），**不需要米哈游专用补丁**。

> ⚠️ **证据分级**：由第 1、3 条推出的"反作弊两道关 = wdfldr 缺失 code 1114 ／ 启动者非 `steam.exe` code 643"，来自外部会话转述，**本机未验证**。这是全案最强的假设，必须由 `m0-game-launch`（真实启动 `YuanShen.exe` 到登录界面）证实或证伪；在此之前一律按"未确认"对待。

---

## 2. 实测证据（本机 2026-12-06，`/tmp/dwp-test`）

最小 env：`STEAM_COMPAT_DATA_PATH` / `STEAM_COMPAT_CLIENT_INSTALL_PATH` / `STEAM_COMPAT_INSTALL_PATH` / `STEAM_COMPAT_APP_ID`。

| # | 验证项 | 结果 |
|---|---|---|
| 1 | 最小 env 能否跑起来 | ✅ rc=0；无需 Steam 客户端、无需 umu、无需运行时容器 |
| 2 | prefix 位置/体积 | `$STEAM_COMPAT_DATA_PATH/pfx`，首建 **266 MB** |
| 3 | DXVK 是否自动部署 | ✅ `pfx/drive_c/windows/system32/{dxgi,d3d11}.dll` 由 Proton 自动拷入 |
| 4 | 盘符 | ✅ 默认 `c:`→`drive_c`、`z:`→`/`，全盘通吃 |
| 5 | `user.reg` 格式 | ✅ `WINE REGISTRY Version 2` + `#arch=win64` + `#time=`，98 节 / 148,955 字节 |
| 6 | 解析器无损性 | ✅ `WineRegistryFile` 读入再 `Serialize()` **字节级完全一致** |
| 7 | 我们写、wine 读 | ✅ 写 `HKCU\Software\miHoYoSDK\...` 后 `files/bin/wine reg query` 原样读回 |
| 8 | MangoHud 来源 | ⚠️ **不是 dwproton 内置**（见下，上一版结论有误） |

### 2.1 关于 MangoHud 的更正

上一版写的"dwproton 内置并自动注入 MangoHud"**是错的**。实测 A/B：

```
MANGOHUD=1      → 日志里 3 行 [MANGOHUD]
env -u MANGOHUD → 0 行
```

且 `dwproton` 目录里没有任何 mangohud 文件（`find … -iname "*mangohud*"` 空），
`/usr/share/vulkan/implicit_layer.d/MangoHud.x86_64.json` 来自宿主的 `mangohud 0.8.4-1.1` 包。
我当时 shell 里恰好带着 `MANGOHUD=1`，误把宿主层当成了 Proton 的能力。

**正确结论**：HUD 是**宿主 MangoHud 的 Vulkan 隐式层**，靠环境变量开启。这也正好对上"像 HUD 这类功能留开关、默认关"的定位——我们的实现就是透传 `MANGOHUD=1` / `MANGOHUD_CONFIG=...`，不内置、不注入。

### 2.2 其它影响架构的发现

- `proton run` 是**异步**的：子进程 stdout 不回传、退出码恒 0；`waitforexitandrun` 用于阻塞等待。
- 没有 `UMU_ID`/`SteamGameId` 时 `protonfixes` 只打印 `Skipping fix execution`，对前缀零副作用。

---

## 3. 能力矩阵：第一优先 vs 兜底

| 能力 | dwproton 路径（默认） | 非 Proton 路径（兜底） | 结论 |
|---|---|---|---|
| runner 发现 | 扫 `compatibilitytools.d/*` + `Proton*` | 扫 `wine`/`wine-staging`/`wine-tkg`、Bottles/Lutris/Heroic 目录 | **保留多 runner**，dwproton 排最前并标注"推荐" |
| 前缀创建 | proton 自建（`Upgrading prefix from None to …`） | 自建（`wineboot`）+ 版本校验 | 两套都要，按 runner 类型分派 |
| DXVK/VKD3D | Proton 自带并自动落盘 | 需组件管理（下载/解压/校验/选组） | **组件管理保留**，仅非 Proton 路径触发 |
| 盘符 | `z:`→`/` 默认已通 | 需 `dosdevices` 映射 | 保留，Windows runner 才用 |
| HUD | 透传 `MANGOHUD=1`（宿主层） | 同 | 统一为透传，**默认关** |
| 游戏启动链 | `proton waitforexitandrun <exe>` → `steam.exe` → 游戏 | `wine <exe>` 或 `wine steam.exe <exe>` | 按 runner 生成 argv |
| 账号快照 | `pfx/user.reg` 段快照 | `<prefix>/user.reg` 段快照 | 同一套实现，路径不同 |
| 进程观测 | 必须（无退出码） | 可用退出码 + 观测双路 | 统一走观测 |

**该删的只有一件事**：把"组件管理"当成**启动前置条件**。它现在是"非 Proton runner 的能力"，不是所有人的必经关卡。

---

## 4. 实现规格

### 4.1 runner 抽象

```
IRunner
├── ProtonRunner   （第一优先：dwproton / 其它 Proton 变体）
├── WineRunner     （兜底：系统 wine / wine-tkg / Bottles 等）
└── CustomRunner   （用户给 argv 模板，关键字替换）
```

`ProtonRuntime { Id, DisplayName, Path, Version, Source, IsRecommended }`，
落盘 `~/.local/share/Starward/runtimes.json`（即代码里 `LinuxPathService.DataDirectory` 之下）；启动前校验路径仍存在。
探测顺序：`/usr/share/steam/compatibilitytools.d/*` → `~/.local/share/Steam/compatibilitytools.d/*`
→ `~/.steam/{steam,root}/compatibilitytools.d/*` → `steamapps/common/Proton*`。
判定 Proton 类：同时有 `proton`（可执行）与 `files/`，版本取 `version` 第二字段（本机 `dwproton-11.0-18`）。
`SteamLinuxRuntime*` 自动排除（无 `proton`）。

**版本锁定策略已定**：不复制 runner，直接用系统包（`dwproton-bin`）。只记录路径+版本用于诊断。

### 4.2 ProtonRunner 会话环境

| 变量 | 必填 | 值 |
|---|---|---|
| `STEAM_COMPAT_DATA_PATH` | ✅ | `~/.local/share/Starward/prefixes/<gameId>`（`LinuxPathService.PrefixesDirectory`） |
| `STEAM_COMPAT_CLIENT_INSTALL_PATH` | ✅ | 可指向空目录（证据 #1） |
| `STEAM_COMPAT_INSTALL_PATH` | ✅ | 游戏安装目录 |
| `STEAM_COMPAT_APP_ID` | ✅ | 固定占位值（如 `0`）。已证"无 `UMU_ID` 时 protonfixes 跳过"，**该取值与误判的关系未验证** |
| `UMU_ID` | ❌ **默认不设** | 设了会切到 `umu.exe` 分支（除非同时设 `UMU_USE_STEAM=1`），启动者不再是 `steam.exe` |
| `MANGOHUD` / `MANGOHUD_CONFIG` | ⬜ 默认关 | HUD 开关开启时透传 |
| `PROTON_LOG=1` | ⬜ | 诊断用 |
| `WINEDLLOVERRIDES` | ❌ | 默认不设 |

`protonfixes` 默认关（不设 `UMU_ID`）；需要逐游戏 fix 时在高级设置里按游戏开。

### 4.3 启动

```
argv: <runtime>/proton waitforexitandrun <gameDir>/<exe>
cwd : 游戏安装目录
env : 上表（+ HUD/诊断等可选）
```

一律用 `ProcessStartInfo.ArgumentList`，不拼字符串、不经 shell。
用户自定义 `pre` 层（gamescope / gamemoderun / 脚本）与 `post` 层（调试 shell，继承同一环境）保留——这就是"调试 shell"和"同环境辅助程序"的正解，不需要单独做两个功能。

### 4.4 prefix 元数据

```
<data>/prefixes/<gameId>/
├── pfx/                    # wine 前缀
└── starward-prefix.json    # { runnerId, runnerVersion, createdBy, gameId, profile, createdAt }
```

目录名不带区服（区服不是隔离维度，见 `AGENTS.md` prefix 模型）。同一游戏需要多套组件组合时，用命名 profile：`prefixes/<gameId>@<profile>`。

启动前比对 `runnerVersion`，不匹配时明确报错并给"重建 / 继续"选项。wine 前缀版本漂移会表现为启动失败或黑屏，这类错误必须翻译成人话，不能让用户对着黑屏猜。

### 4.5 退出与时长

- 不读 `proton` 的退出码（恒 0）。
- 观测：轮询该 prefix 下的 `wineserver`/游戏进程（wine 会截断进程名，需前缀匹配），或看 `pfx` 上的 `creation_sync_guard`。
- 时长 = 首个游戏进程出现 → 最后消失。

---

### 4.6 区服切换（运行期）

- **核心动作只有一个**：把 `<installDir>/config.ini` 的 `channel` 改成目标渠道（官服 `1` / B 服 `14`）。**只改这一行**，其余键与字节原样保留；`cps` / `sub_channel` 属可选，不承担切服语义。
- **不经过** `GameConfigIni` / `Microsoft.Extensions.Configuration.Ini` 往返重写：`SetGameConfigIniAsync` 里的 `AppendIfNotEmpty` 会丢掉空值键（例如官方文件里的 `downloading_mode=`），还会重排键序。它属于安装收尾路径，不拿来切服。
- **官服 → B 服**：缺渠道 SDK 时走 Starward 现成的 B 服客户端安装能力补（`hk4e_bilibili` → `T2S0Gz4Dr2`）。
- **B 服 → 官服**：无需清理。
- **不动 prefix**：客户端与账号目录复用同一个，隔离单元是"游戏"而不是"游戏×区服"。
- **与 Starward 原有模型的分工**：`LauncherConfig.Channel/SubChannel` 是"装哪个渠道包"的静态标识，`Region` 只分国服/国际服；运行期改 `channel` 是**新增能力**，与"安装 B 服客户端"是两条不同路线，UI 上必须分开表述。

---

## 5. 里程碑影响

### 5.1 取消的（限定在 dwproton 路径）

- 要求用户预装 `wine-staging` / `umu-launcher` / `winetricks` —— 取消
- 为 dwproton 路径写 `wineboot` 首建、DXVK 下载、盘符映射 —— 不写
- umu 容器化验证（pressure-vessel / slr）—— 取消

### 5.2 保留的（兜底路径，排在 dwproton 路径之后）

- `PrefixManager`（wine 前缀生命周期、版本校验、原子修复）
- `DxvkManager`（组件索引/下载/解压/校验/选组）
- `DrivesMapper`（dosdevices）
- `WineRunner` / `CustomRunner`

即 AAGL 同构能力**不删**，只是不再是启动前置。

### 5.3 工期

`M2 Wine 运行时与启动` 从 4 周压到约 **3–3.5 周**（dwproton 路径省下 1–1.5 周；兜底路径仍需原工作量，但可后置到 M3）。

该数字**不含** 5.5 的 WebView 修复主线，也不含 Skia 重写（Codec / Widget / Screenshot）。总工期必须把这三条并列计入，否则算出来的排期交付不了"功能面全过"。

### 5.4 M0 闸门

| Gate | 定义 | 现状 |
|---|---|---|
| `m0-proton-env` | 最小 env 规格 + argv 分支确认 + 不设 `UMU_ID` | ✅ 完成 |
| `m0-registry` | dwproton 前缀下建 prefix + 写 `user.reg` + wine 读回 | ✅ 完成 |
| `m0-hud` | 确认 HUD 来自宿主层而非 Proton（A/B 实测） | ✅ 完成 |
| `m0-xaml` / `m0-compat` / `m0-desktop` / `m0-perf` | 不变 | 1/2、1/2、4/4、0 |
| `m0-game-launch` | `proton waitforexitandrun ~/Games/hk4e_cn/YuanShen.exe` 到登录界面 | ⬜ 待做 |

### 5.5 新增主线：WebView 修复（不属于 M0，但排在所有页面之前）

功能面审计（`feature-audit.md`）的结论：**WebView2 在 7 个功能里共 183 处引用**（GameRecord 52、Passport 30、Update 26、Gacha 25、GameLauncher 21、GameInstall 17、ViewHost 12），而 Uno Linux 的 WebView 子窗口存在"固定约 200×150、不随布局"的缺陷（`m0-desktop.md`）。

按"fork 即用，PR 顺带"的口径：

1. fork `Uno.WinUI` 的 WebView（WebKitGTK host），定位子窗口尺寸来源并修正；
2. `dotnet pack` 到本地 feed，仓库直接引用；
3. 记入 patch 台账（改了什么、为什么、如何跟随 Uno 升级）；
4. 修复后 `m0-webview` 闸门重跑，验收标准 = WebView 填充布局区域 + 内容随窗口缩放。

这条主线不做完，"完整移植"里的 7 个功能无法验收，排期上不能放在 M5 之后。

---

## 6. 已定裁决（2026-12-06）

1. **不复制 runner**，直接用系统包（`dwproton-bin`），只记录路径+版本。
2. **第一优先维护 Arch 系 / AUR**；其他发行版"或许可用但不优先"，README 标注。
3. **HUD 等附加功能一律留开关，默认关**（含 MangoHud、protonfixes 游戏 fix）。

---

## 7. 风险

| 风险 | 对策 |
|---|---|
| 系统包升级导致 runner 漂移（无法锁版本） | `runtimes.json` 记版本，UI 展示；启动失败给可复制的诊断命令 |
| 无运行时容器，依赖宿主库 | 第一方只承诺 Arch 系（CachyOS 实测） |
| 兜底路径（wine）与 Proton 路径行为不一致 | runner 类型决定分派，不混用；同一游戏不同 runner 视为不同 prefix |
| 退出码不可靠 | 进程观测为唯一真相；崩溃解析放 M4 |
| 反作弊/ToS | 不变：非官方、无支持、风险自担；不内置绕过 |
