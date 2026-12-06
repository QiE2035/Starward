# 移植状态与交接（单一事实来源）

> **新会话/新接手者先读这份**，再读 `AGENTS.md`（决策）与各专项文档。
> 最后更新：2026-12-06。凡与代码冲突，以代码行为为准并立刻改本文。

---

## 1. 当前仓库状态

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno` |
| HEAD | `02134bc docs(linux): adopt system dwproton as first-party runtime` |
| 未提交 | 7 项：`AGENTS.md`、`docs/linux-port/feature-audit.md`、`ui-spec.md`、`state.md` 为新增；`plan-dwproton-first.md`、`m0-desktop.md`、`m0-win2d-probe.md`、`m0-xaml-spike.md` 为修改 |
| 解决方案 | `Starward.slnx` |
| Uno 版本 | `global.json` → `Uno.Sdk 7.0.22` |
| 外壳 TFM | `src/Starward.LinuxApp`：`net11.0-desktop`，`UnoFeatures=Skia;Toolkit;WebView;MediaPlayerElement` |

### 已实现的 Linux 平台层（`src/Starward.Linux`）

```
LinuxPathService.cs             XDG 解析 + portable 覆盖；DataDirectory=~/.local/share/Starward、PrefixesDirectory=DataDirectory/prefixes
Accounts/GameAccountStore.cs
Accounts/WineAccountRegistry.cs 账号快照（整段 reg 段）
Interop/SingleInstanceService.cs XDG_RUNTIME_DIR Unix socket 单实例
Process/ProcessRunner.cs        外部进程白名单执行
Registry/WineRegistryFile.cs    user.reg 解析/序列化（字节级无损）
Registry/WineRegistrySection.cs
Registry/WineRegistryText.cs
Registry/WineRegistryValue.cs
Registry/WineRegistryValueKind.cs
Tray/StatusNotifierItemHost.cs  低层 Tmds.DBus 手写（**shim，待补 issue**）
Tray/TrayItemInfo.cs
Tray/TrayService.cs
```

测试：`tests/Starward.Tests` 6 个测试文件（Registry / Process / Accounts / Paths / SingleInstance / Tray），上次全量运行 35 个用例通过（2026-12-06 早）。

---

## 2. 环境事实（本机，2026-12-06）

| 项 | 值 |
|---|---|
| 发行版/GPU | CachyOS，NVIDIA RTX 3050 Laptop（620.73.04） |
| 运行时 | `dwproton-bin 1:11.0_18-1` → `/usr/share/steam/compatibilitytools.d/dwproton/`（`proton` 是 Python 脚本，`version` 文件为 `dwproton-11.0-18`） |
| HUD | `mangohud 0.8.4-1.1`，层文件 `/usr/share/vulkan/implicit_layer.d/MangoHud.x86_64.json`（**宿主层，不是 Proton 能力**） |
| 游戏 | `~/Games/hk4e_cn`（原神，现 `channel=14` = B 服）、`~/Games/hyg_cn`（星布谷地 1.0.0）、`~/Games/nap_cn`（绝区零 3.4.0）、`~/Games/miHoYo Launcher/` |
| 原神插件 | `YuanShen_Data/Plugins/` 是 **B 服套件**：`BLPlatform64`、`PCGameSDK.dll`、`ZFEmbedWeb.dll`、`ZFProxyWeb.dll`、`TencentGME.dll`、`HoYoChannel.dll` |

---

## 3. 已定决策

| # | 决策 | 依据文档 |
|---|---|---|
| D1 | **dwproton 第一优先且唯一必须跑通**；系统 wine / umu / 自定义 runner 保留为兜底，不删不降级 | `AGENTS.md`、`plan` §3 |
| D2 | `umu-run` 不否定、不加"不优先"标记 | `AGENTS.md` |
| D3 | **prefix 隔离单元 = 一个游戏**（`prefixes/<gameId>`），多套组件组合用 `@profile`；不按区服分裂 | `AGENTS.md` |
| D4 | **切服 = 只改 `config.ini` 的 `channel` 一行**（官 1 / B 14）；官→B 缺 SDK 走 Starward 现有 B 服安装能力；B→官不清理；不动 prefix | `AGENTS.md`、`plan` §4.6 |
| D5 | 界面：**「运行环境」页**（全局，设置之上）+ **游戏页**（每游戏）；运行环境页只留 prefix 只读总览与维护 | `ui-spec.md` |
| D6 | 附加程序两档时机（随游戏启动须在游戏进程出现后派生 / 手动同环境）；**包装层 ≠ 附加程序** | `AGENTS.md`、`ui-spec.md` §5 |
| D7 | **契约优先**：有规范用 API；无契约可用 CLI 或直读+回验；**热路径禁 spawn** | `AGENTS.md` |
| D8 | **fork 即用，PR 顺带**；每处 fork/patch 记台账；本地 shim 必须挂 issue | `AGENTS.md` |
| D9 | 依赖替换：Win2D/ComputeSharp/Codec → SkiaSharp；GameInput → `Silk.NET.SDL`；Vanara → libc/XDG/portal；H.NotifyIcon → 自建 SNI | `AGENTS.md` |
| D10 | M0 的 `<Page Remove>` 只是构建策略；交付按功能面全量验收 | `AGENTS.md`、`m0-xaml-spike.md` |
| D11 | **Overlay（网页覆盖层）与 HDR 直通列为功能缺失**，gamescope/MangoHud 不算等价替代 | `AGENTS.md`、`feature-audit.md` §2 |
| D12 | 星布谷地 `hyg_cn`（`ERYDdvf0w8`）识别但**未验收** | `AGENTS.md` |
| D13 | **不复制 runner**，用系统包；第一优先维护 Arch 系/AUR | `plan` §6 |

---

## 4. 实测事实（本机可复现）

| # | 事实 | 复现方式 |
|---|---|---|
| F1 | 最小 env 只需 `STEAM_COMPAT_DATA_PATH` / `_CLIENT_INSTALL_PATH`（可空目录）/ `_INSTALL_PATH` / `_APP_ID`，`proton run` rc=0 | `/tmp/dwp-test` 下构造 env 后 `dwproton/proton run sleep` |
| F2 | prefix 位于 `$STEAM_COMPAT_DATA_PATH/pfx`，首建 **266 MB** | `du -sh pfx` |
| F3 | DXVK/VKD3D 由 Proton 自动落盘 | `ls pfx/drive_c/windows/system32/{dxgi,d3d11}.dll` |
| F4 | 盘符默认 `c:`→`drive_c`、`z:`→`/` | `ls pfx/dosdevices` |
| F5 | `user.reg` 结构：`WINE REGISTRY Version 2` + `#arch=win64` + `#time=`，**98 节 / 148,955 字节** | `head -3 pfx/user.reg` |
| F6 | `WineRegistryFile` 读入再 `Serialize()` **字节级完全一致** | `tests/Starward.Tests/Registry/WineRegistryFileTests.cs` |
| F7 | 我们写 `HKCU\Software\miHoYoSDK\...` 后，`files/bin/wine reg query` 原样读回 | 手工 reg query |
| F8 | `proton:2546-2568`：默认分支 argv = `[wine, "c:\\windows\\system32\\steam.exe"] + sys.argv[2:]`；`UMU_ID` 存在且 `UMU_USE_STEAM != "1"` 才走 `umu.exe` | 读源码 |
| F9 | `proton run` **异步**：不回传子进程 stdout、退出码恒 0；`waitforexitandrun` 阻塞等待 | 实测 |
| F10 | 无 `UMU_ID`/`SteamGameId` 时 protonfixes 只打印 `WARN: Skipping fix execution...`，对前缀零副作用 | 实测日志 |
| F11 | HUD 来自宿主 MangoHud 隐式层：`MANGOHUD=1` → 3 行 `[MANGOHUD]`，`env -u MANGOHUD` → 0 行；dwproton 目录内无 mangohud 文件 | A/B 实测 |
| F12 | `dwproton-bin` 许可 BSD-2/LGPL-2.1/Zlib/MIT/MPL → **无 GPL 传染**，Starward 可保持 MIT | 读包内 license |
| F13 | 真实 `config.ini` 三样本对比：`hk4e_cn`（**已被 AAGL 改写**：`[General]` 仅 channel/cps/game_version/sub_channel）；`nap_cn`/`hyg_cn`（官方形状：另有 `uapc={...}` JSON 值、`downloading_mode=`（空值）、`plugin_<id>_version`） | `cat ~/Games/*/config.ini` |
| F14 | `SetGameConfigIniAsync` 的 `AppendIfNotEmpty` 会**丢掉空值键**（如 `downloading_mode=`），且重排键序 → 不可用于切服 | 读 `GameConfigService.cs` |
| F15 | Starward 的 B 服是独立 launcher（`hk4e_bilibili` → `T2S0Gz4Dr2`）；`LauncherConfig.Channel/SubChannel` 是"装哪个渠道包"，`Region` 只分国服/国际服 | 读 `GameId.cs:45`、`LauncherId.cs:14`、`LauncherConfig.cs` |
| F16 | 功能面：`Features/` = **23 目录 + 4 基类文件**；WebView2 **183 处**（7 功能）；Win2D/Canvas **~200 处**（5 功能） | `feature-audit.md` |

---

## 5. 待验证假设（写代码前必须知道的）

| # | 假设 | 状态 | 验证方法 |
|---|---|---|---|
| A1 | 米哈游反作弊两关：wdfldr 缺失 → code 1114；启动者非 `steam.exe` → code 643 | **外部转述，未验证**（全案最强假设） | `m0-game-launch`：`proton waitforexitandrun ~/Games/hk4e_cn/YuanShen.exe` 到登录界面 |
| A2 | `STEAM_COMPAT_APP_ID` 取值影响 protonfixes 行为 | 未验证 | 对比不同 APP_ID 下日志 |
| A3 | 同 prefix 已有进程时，反作弊是否拒绝后续启动 | 未验证 | 双开实验 |
| A4 | B 服账号在 `user.reg` 中的键名是否与官服一致 | 未验证 | 对比 B 服/官服登录后的 reg 差异 |
| A5 | 星布谷地（`hyg_cn`）在 dwproton 下可运行 | 未验证 | 单独试跑 |

---

## 6. 缺口台账

| 缺口 | 影响 | 处置 | 状态 |
|---|---|---|---|
| **Uno Linux WebView 子窗口固定 ~200×150** | **7 功能 / 183 处引用** | fork Uno WebKitGTK host，本地 feed | 未开始（第一主线） |
| Win2D/ComputeSharp 效果（effect graph、滤镜） | 5 功能 / ~200 处 | SkiaSharp 自绘 + `RuntimeEffect` | 未开始（第二主线） |
| `Tmds.DBus` 高层 `Properties.GetAll` 报 `UnknownMethod` | 托盘 | 现用手写低层 = **shim** | 待补 issue 或 fork |
| Uno `Image.NineGrid` 未实现（Uno0001） | 9-slice 显示 | 模板中已移除绑定 | 待上游 |
| portal `GlobalShortcuts` | 全局快捷键 | 依赖合成器 | 未处理 |
| Uno X11 分数缩放 | DPI 显示 | 未验证 | 未处理 |
| 语音包管理 / 文件校验修复 / 安装目录迁移 | 功能完整度 | 排 M2 之后 | 未排 |
| GameInstall 的 `NU1201`（`net11.0-windows7.0`） | 服务层引用 | 改 TFM + 平台条件编译 | 未做 |

---

## 7. 下一步（推荐顺序）

1. **`m0-game-launch`**：验证 A1。地基不成立，其余排期无意义。产出写回 `plan` §5.4 闸门表。
2. **WebView fork**：`plan` §5.5 的四步（fork → pack 到本地 feed → 记台账 → 重跑闸门）。
3. **dwproton runner 实现**：`ProtonLocator`（扫 `compatibilitytools.d`，排除 `SteamLinuxRuntime`）→ `ProtonSession`（env/argv/prefix 元数据）→ `ProcessWatcher`（不依赖退出码）。
4. **Skia 重写**：Codec 最小集先行（缩略图/裁剪），完整版随后。

**待用户拍板**：先 1 还是先 2（建议 1）。

---

## 8. 文档索引

| 文件 | 内容 |
|---|---|
| `AGENTS.md` | 项目决策集合（目标/运行时/prefix/技术取舍/界面/附加程序/文档纪律） |
| `docs/linux-port/state.md` | **本文**：状态、决策、实测事实、待验证假设、缺口、下一步 |
| `docs/linux-port/plan-dwproton-first.md` | 运行时方案：机制、实测、能力矩阵、env/argv 规格、切服、里程碑 |
| `docs/linux-port/feature-audit.md` | 功能面审计（23 目录 + 4 基类），逐项方案与验收 |
| `docs/linux-port/ui-spec.md` | 运行环境页 / 游戏页 / 切服对话框 / 附加程序 / 调试 shell |
| `docs/linux-port/m0-desktop.md` | 单实例、WebView 缺陷、MediaPlayerElement、SNI 托盘实测 |
| `docs/linux-port/m0-win2d-probe.md` | Win2D 能力边界、媒体播放路径 |
| `docs/linux-port/m0-xaml-spike.md` | Uno XAML 编译闸门三轮实验与结论 |

截图：`m0-webview.png`（WebView 尺寸缺陷）、`m0-media.png`（libvlc 内嵌）、`m1-shell.png`（外壳）。

---

## 9. 变更日志

**2026-12-06**
- 实测 dwproton 8 项（F1–F3、F5–F11），推翻"dwproton 内置 MangoHud"的旧结论。
- 建项目级 `AGENTS.md`（从全局文件迁出技术决策）。
- 产出功能面审计 `feature-audit.md`、界面规格 `ui-spec.md`、本交接文档 `state.md`。
- 对齐 `plan`：prefix 路径去区服维度、存储路径与代码一致、删除无出处的错误串、反作弊结论加证据分级、新增 §4.6 切服与 §5.5 WebView 主线。
- 撤回两处错误判断：切服需改三键（实为一键）、B→官需清理 SDK（实为无需）。
- 教训：`02134bc` 是在用户只说"先看看"时擅自提交的，已确认不应发生——提交必须由用户明确要求。
