# 方案变动：以系统 dwproton 为第一方运行时

> 对齐口径：**不再使用 wine-staging、umu-launcher、winetricks 等外部包**；第一方运行时 = 本机已安装的 `dwproton`（Proton-CachyOS 系，wine 11.0），由我们自己实现的最小托管层直接驱动。
>
> 分支 `feat/linux-uno` ｜ 记录时间 2026-12-06 ｜ 所有结论均在本机实测

---

## 0. 一句话

原来我们把 Linux 运行时层设计成"组件编排器"（装 wine、建 prefix、装 DXVK、管盘符、包 HUD）。
改成 dwproton 之后，这些**全部由 Proton 自己做**，我们的运行时层退化为两件事：

1. **环境构造器**：拼 `STEAM_COMPAT_*` 等环境变量；
2. **进程监督器**：拉起 `proton`、观测进程、回收状态。

这不是"少装几个包"，是**砍掉整个组件管理层**。

---

## 1. 决定性机制（读源码确认，不是推测）

`/usr/share/steam/compatibilitytools.d/dwproton/proton` 是 Python 脚本，`run()` 里 argv 有三条分支
（`proton:2546-2568`）：

```python
elif "UMU_ID" in os.environ and os.environ.get("UMU_USE_STEAM", "0") != "1":
    ... argv = [wine, "c:\\windows\\system32\\umu.exe"]      # umu 路径
else:
    ... argv = [wine, "c:\\windows\\system32\\steam.exe"]    # 默认路径
rc = self.run_proc(adverb + argv + sys.argv[2:] + self.cmdlineappend)
```

三个直接后果：

1. **默认路径下，游戏永远由 `steam.exe` 拉起**——这正是米哈游反作弊"检查启动者而非进程名"所需的关 2。
2. **只要不设 `UMU_ID`，就完全不走 umu 分支**——`umu-launcher` 对我们没有存在意义，删掉。
3. `steam.exe` 与 `wdfldr.sys` 是 Proton 自带的（`files/lib/wine/x86_64-windows/` 下各一份），
   关 1（`wdfldr.sys` 缺失 → code 1114）由 Proton 直接满足，**不需要任何米哈游专用补丁**。

> 推论：`proton run <game.exe>` 与"手动 wine 启动"在反作弊视角下是两回事。前者天然合法，后者才需要补丁。

---

## 2. 实测证据（本机，2026-12-06）

全部在 `/tmp/dwp-test` 下跑，env 只有四个变量：

```bash
export STEAM_COMPAT_DATA_PATH=/tmp/dwp-test/prefix
export STEAM_COMPAT_CLIENT_INSTALL_PATH=/tmp/dwp-test/steam   # 空目录即可
export STEAM_COMPAT_INSTALL_PATH=/tmp/dwp-test/game
export STEAM_COMPAT_APP_ID=0
/usr/share/steam/compatibilitytools.d/dwproton/proton run cmd /c "echo hi"
```

| # | 验证项 | 结果 |
|---|---|---|
| 1 | 最小 env 能否跑起来 | ✅ rc=0；无需 Steam 客户端、无需 umu、无需 steam-runtime 容器 |
| 2 | prefix 位置/体积 | `$STEAM_COMPAT_DATA_PATH/pfx`，首次创建后 **266 MB** |
| 3 | DXVK 是否自动部署 | ✅ `pfx/drive_c/windows/system32/{dxgi,d3d11}.dll` 已存在（Proton 自动拷入） |
| 4 | 盘符 | ✅ 默认 `c:`→`drive_c`、`z:`→`/`（全盘通吃，不需要再管盘符映射） |
| 5 | `user.reg` 格式 | ✅ `WINE REGISTRY Version 2` + `#arch=win64` + `#time=`，98 节 / 148,955 字节 |
| 6 | 我们的解析器能否无损处理 | ✅ `WineRegistryFile` 读入再 `Serialize()` **字节级完全一致**（`roundtrip_identical=True`） |
| 7 | 我们写注册表，wine 能否读到 | ✅ 写入 `HKCU\Software\miHoYoSDK\MIHOYOSDK_ADL_PROD_CN_h3123967166="PROBE-VALUE-42"` 后，`files/bin/wine reg query` 原样读回 |
| 8 | MangoHud 是否需要外挂 | ❌ 不需要：dwproton 已内置并自动注入（日志里 `[MANGOHUD] hwmon: using input ...`） |

**额外发现（影响架构）**：

- `proton run` 是**异步**的：子进程 stdout 不回传、退出码恒为 0；`waitforexitandrun` 用于阻塞等待。
  → 游玩时长/崩溃判定**不能依赖退出码**，必须用进程观测。
- `protonfixes` 在没有 `UMU_ID`/`SteamGameId` 时只打印
  `WARN: Skipping fix execution. Execution conditions are not satisfied.`，对前缀零副作用。
  → 默认不设 `UMU_ID` 是最干净的状态。

---

## 3. 组件级变动（相对原方案）

| 原设计 | 新设计 | 理由 |
|---|---|---|
| `WineLocator` 扫 wine/Proton/Heroic/Lutris/Bottles | **`ProtonLocator`：只认 Proton 类目录**，读 `compatibilitytool.vdf` + `version` | 第一方只承诺 dwproton；其余仅作"发现"，不作承诺 |
| `PrefixManager`（自带 `wineboot`、版本升级、原子修复） | **删除**。prefix 由 `proton` 首次运行时自建（日志 `Upgrading prefix from None to dwproton-11.0-17`） | 自己建 prefix 反而会与 Proton 的 `creation_sync_guard` 打架 |
| `DxvkManager`（组件索引/下载/解压/校验） | **删除** | Proton 内置并把 dll 拷进前缀（证据 #3） |
| `DrivesMapper`（dosdevices 符号链接） | **删除** | `z:`→`/` 默认已通（证据 #4），游戏放在任何路径都能被 Windows 侧看到 |
| `SessionStore`（账号快照） | **保留**，路径改为 `$DATA/pfx/user.reg` | 格式已验证（证据 #5/#6/#7） |
| `LaunchPlanner`（拼 `bash -c` 字符串） | **改为产出 env 字典 + argv 数组**，`ProcessStartInfo.ArgumentList` 直传 | 不经过 shell，无引号/空格/注入问题 |
| `mangohud` 外层包装 | **改为透传**：`MANGOHUD=1` / `MANGOHUD_CONFIG=...` | dwproton 自带 HUD（证据 #8） |
| `gamemoderun` / `gamescope` 外层包装 | **保留**（用户显式开启时才加） | 它们是独立程序，不属于 Proton |
| `ProcessWatcher` | **升级为主要信号源**（不再有退出码可用） | 见证据"额外发现" |
| `umu-launcher` | **不引入** | `proton:2546` 分支已证明不需要 |
| `winetricks` | **不引入**（protonfixes 自带一份 `files/.../winetricks`，仅在显式调用时用） | 我们不做组件安装 |

**净效果**：`Starward.Linux` 从"组件管理器"缩成"`ProtonSession` + `ProcessWatcher` + 既有注册表/托盘/单实例"。

---

## 4. 实现规格

### 4.1 运行时探测

候选路径（按优先级）：

```
/usr/share/steam/compatibilitytools.d/*/compatibilitytool.vdf      # 系统包（本机 dwproton 在这）
~/.local/share/Steam/compatibilitytools.d/*/
~/.steam/steam/compatibilitytools.d/*/
~/.steam/root/compatibilitytools.d/*/
（可选）~/.local/share/Starward/runners/*/                          # 用户自备副本
```

判定为 Proton 类：目录下同时存在 `proton`（可执行）与 `files/`；版本取 `version` 文件第二个字段
（本机 `1796092967 dwproton-11.0-18`）。`SteamLinuxRuntime` 之类的 vdf 会被自动排除（没有 `proton`）。

记录：`ProtonRuntime { Id, DisplayName, Path, Version, Source }`，落盘到
`~/.local/share/starward/linux/runtimes.json`，启动前校验路径仍存在。

### 4.2 会话环境

| 变量 | 必填 | 值 |
|---|---|---|
| `STEAM_COMPAT_DATA_PATH` | ✅ | `~/.local/share/starward/linux/prefix/<gameId>-<channel>` |
| `STEAM_COMPAT_CLIENT_INSTALL_PATH` | ✅ | 可指向空目录（证据 #1） |
| `STEAM_COMPAT_INSTALL_PATH` | ✅ | 游戏安装目录 |
| `STEAM_COMPAT_APP_ID` | ✅ | 用固定值（如 `0`），避免 protonfixes 误判为 Steam 游戏 |
| `STEAM_COMPAT_TOOL_PATHS` | ⬜ | 需要 protonfixes 精确定位时再补 |
| `UMU_ID` | ❌ **默认不设** | 设了会切到 `umu.exe` 分支，反作弊关 2 反而失守 |
| `MANGOHUD` / `MANGOHUD_CONFIG` | ⬜ | 用户开 HUD 时透传 |
| `PROTON_LOG=1` | ⬜ | 诊断；日志落在 `$DATA/steam-<appid>.log` |
| `WINEDLLOVERRIDES` | ❌ | 默认不设，交给 Proton |

### 4.3 启动

```
argv: <runtime>/proton waitforexitandrun <gameDir>/<exe>
cwd : 游戏安装目录
env : 上表
```

- `waitforexitandrun` 用于"启动并等"；若 UI 需要立即返回，用 `run` 后转 `ProcessWatcher`。
- 一律 `ArgumentList`，不拼字符串、不经 shell。

### 4.4 prefix 与状态

```
<data>/prefix/<game>-<channel>/
├── pfx/                 # 真正的 wine 前缀
│   ├── drive_c/
│   ├── dosdevices/{c:,z:}
│   ├── user.reg         # 账号快照目标
│   ├── system.reg
│   └── userdef.reg
└── starward-prefix.json # { runtimeId, runtimeVersion, gameId, channel, createdAt }
```

`starward-prefix.json` 是硬要求：prefix 对创建它的 wine 敏感（用户实际踩过
`wine client error:0: version mismatch 963/979`）。启动前比对 `runtimeVersion`，不匹配时**明确报错并给出"重建/继续"选项**，不让用户对着黑屏猜。

### 4.5 退出与时长

- 不读 `proton` 的退出码（恒 0）。
- 观测方式：轮询 `/proc` 中该 prefix 下的 `wineserver`/游戏进程（wine 会截断进程名，需前缀匹配），
  或检查 `pfx` 上是否仍持有 `creation_sync_guard` 锁。
- 时长 = 首个游戏进程出现 → 最后一个消失。CRASH 判定留到 M4，先用"异常退出码/日志"兜底。

---

## 5. 里程碑变动

### 5.1 取消的待办（原计划里最重的一块）

- 安装/验证 `wine-staging`、`umu-launcher`、`winetricks` —— **全部取消**
- `PrefixManager` 的 `wineboot` 首建、版本升级、原子修复 —— 取消
- `DxvkManager`（组件 git 索引、tar 解压、校验和、异步 DXVK 选组）—— 取消
- `DrivesMapper` —— 取消
- umu 容器化验证（pressure-vessel / slr）—— 取消

`M2 Wine 运行时与启动` 从 **4 周压到 2–2.5 周**，剩下的只有：探测、env、argv、prefix 元数据、进程观测、gamescope/gamemode 外层。

### 5.2 M0 闸门调整

| Gate | 原定义 | 新定义 | 现状 |
|---|---|---|---|
| `m0-registry` | wine-staging 下 `reg` 往返 | **dwproton 前缀**下建 prefix + 写 `user.reg` + wine 读回 | ✅ 已完成（证据 #1/#5/#6/#7） |
| `m0-proton-env` | 无 | 最小 env 规格 + `proton run` 三条 argv 分支确认 + 不设 `UMU_ID` 的决策 | ✅ 已完成（§1、§4.2） |
| `m0-xaml` / `m0-compat` / `m0-desktop` / `m0-perf` | 不变 | 不变 | 1/2、1/2、4/4、0 |
| `m0-game-launch`（新增） | 无 | 用 `proton waitforexitandrun` 拉起 `~/Games/hk4e_cn/YuanShen.exe`，进入登录界面 | ⬜ 待做（本机三款游戏已安装，可直接测） |

### 5.3 许可证影响（顺带解决）

`dwproton-bin 1:11.0_18-1` 的许可为 `BSD-2-Clause / LGPL-2.1-only / Zlib / MIT / MPL-2.0`，**无 GPL 传染**；
且我们通过 **进程调用**（exec）使用它，属聚合而非链接。加上 DXVK/盘符/组件管理都不再抄 AAGL，
**原先"必须整体 GPL-3.0"的约束消失，Starward 可以保持 MIT**。

---

## 6. 新增风险

| 风险 | 说明 | 对策 |
|---|---|---|
| 版本漂移 | `dwproton-bin` 由系统包管理升级（本机 1.6 GB），我们无法锁定 | `runtimes.json` 记录路径+版本，UI 展示；启动失败打印可复制的诊断命令；支持用户自备副本覆盖 |
| 无运行时容器 | 没有 umu/slr 的容器化，依赖宿主库 | 第一方只承诺 Arch 系（CachyOS 实测）；其他发行版标注"未验证" |
| protonfixes 副作用 | 若设了 `UMU_ID`，protonfixes 会改环境（如 genshin fix 设 `UMU_USE_STEAM=1`、`WINE_DISABLE_VULKAN_OPWR=1`），upscaler 逻辑还可能替换 DLSS 文件 | 默认不设 `UMU_ID`；高级设置里显式开关 |
| 退出码不可靠 | 进程监督是唯一真相来源 | 见 §4.5；M4 再加日志/崩溃目录解析 |
| 反作弊/ToS | 不变：非官方、无支持、风险自担 | README 明示；不内置任何绕过 |

---

## 7. 待确认（3 条，定了就能开工 M1）

1. **是否允许把 dwproton 复制到 `~/.local/share/Starward/runners/` 以锁定版本？** 代价约 +1.6 GB/份，好处是游戏更新后 runner 不被包管理器悄悄换掉。
2. **第一方是否只承诺 Arch 系（AUR）？** 其他发行版按"实验"标注。
3. **protonfixes 默认开还是关？**（默认关 = 不设 `UMU_ID`，最干净；开 = 需要逐游戏维护 ID 映射）
