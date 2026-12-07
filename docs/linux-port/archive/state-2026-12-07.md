# 移植状态与交接（单一事实来源）

> **新会话/新接手者先读这份**，再读 `AGENTS.md`（决策）与各专项文档。
> 最后更新：2026-12-06。凡与代码冲突，以代码行为为准并立刻改本文。

---

## 1. 当前仓库状态

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno` |
| HEAD | `088985b docs(linux): align all porting documents to the confirmed scope` |
| 未提交 | 无（文档对齐已在 `088985b` 提交；后续改动另起提交） |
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
| F17 | **dwproton 能真实拉起原神并过反作弊**：`proton waitforexitandrun YuanShen.exe` → 出现 `原神` 窗口（`steam_proton` 类，1536×864）、渲染正常、协议弹窗可交互。进程链 `proton → steam.exe → YuanShen.exe → BLPlatform64/PCGamePlatform.exe + game_security_protection.exe`，日志无 1114/643/103 | `docs/linux-port/m1-genshin-agreement.png`、`/tmp/sv-hk4e/run.log` |
| F18 | 该案例中 B 服渠道 SDK 是 **CEF 4.1.8**（`PCGamePlatform.exe --type=gpu-process ... BLWebBrowser`），隐私弹窗由 CEF 绘制；合成器 EIS 与 uinput 绝对坐标点击均可作用于游戏本体对话框，但**打不进该 CEF 弹窗**（Enter 亦无效） | 实测 4 种注入路径 |
| F19 | 首建 prefix 实际 **333 MB**（含 protonfixes 写入的 FSR4 upscaler 组件） | `du -sh /tmp/sv-hk4e/prefix` |
| F20 | **Uno 7.0.65 的 WebView 子窗口尺寸缺陷已不存在**：真实 XWayland 会话中 `<WebView2 Source="file:///tmp/wvprobe/index.html">` 的 X11 子窗口跟随布局逐帧同步（页面自报 449×425 与布局 DIP 一致；窗口改 1300×800 后变 931×685）。旧结论"固定约 200×150"来自 Uno 7.0.22 + Xvfb | `/tmp/wvprobe/index.html`，`WEBKIT_DISABLE_DMABUF_RENDERER=1 STARWARD_PROBE=webview` |
| F21 | **NVIDIA 上 WebView 白屏真因是 WebKit 的 DMABUF 渲染器**：不设变量时全白、日志反复 `Failed to create GBM buffer of size 818x692: 无效的参数`；设 `WEBKIT_DISABLE_DMABUF_RENDERER=1` 后正常渲染，DPR 1.25 正确 | 同一页面对照两次启动 |
| F22 | **`WebResourceRequested` 在 X11(WebKitGTK) 实现里没有落地**：托管契约有该事件与 `AddWebResourceRequestedFilter`，但 `Uno.UI.WebView.X11.dll` 搜不到实现符号；`ScriptMessageReceived`（通道 `unoWebView`）与 `ExecuteScript` 有实现 | `ilspycmd -l c Uno.UI.WebView.X11.dll` |
| F23 | **运行时层端到端已通**：`ProtonLaunchIntegrationTests`（`STARWARD_E2E=1` 门控）用 `ProtonSession.Build` + `ProcessRunner.Start` + `ProcessWatcher.WaitForAsync` 真实拉起 `YuanShen.exe`，首建 prefix 328 MB，冷启动到游戏进程出现约 4–8 秒；session 结束后 prefix 可被完全清空 | `dotnet test --filter ProtonLaunchIntegrationTests`（2026-12-07），全量 57 个单测全绿 |
| F24 | **`proton waitforexitandrun` 全程常驻**（只有 `proton run` 会提前返回），因此"游戏是否在跑"只能靠 `/proc` 观测；另 Proton 导出的 `WINEPREFIX` **带尾斜杠**（`.../pfx/`），比对前缀必须先 `TrimEnd('/')` | 采样 `/proc/*/environ`（F23 同一轮） |
| F25 | 新 prefix 里第一个出现的进程是 `wineboot.exe`，不是游戏；"启动成功"必须用谓词匹配 `YuanShen.exe`，否则会把 prefix 初始化误判成游戏已起 | 同上 |
| F26 | **更正（2026-12-07）**：~~`WEBKIT_DISABLE_DMABUF_RENDERER` 进程内设置无效~~ —— 只有 **`Environment.SetEnvironmentVariable`** 无效（它写的是运行时的环境副本）；改用 `libc setenv`（`WebViewEnvironment.NativeWriter`）在 `Program.Main` 首行写入即可生效，不需要自重启。真机 `env -u WEBKIT_DISABLE_DMABUF_RENDERER -u STARWARD_REEXEC` 下 0 条 GBM 报错、页面正常渲染（`dmabuf-inprocess.png`）；自重启相关代码已删除，`STARWARD_REEXEC` 不再使用 | `env -u WEBKIT_DISABLE_DMABUF_RENDERER -u STARWARD_REEXEC STARWARD_PROBE=webview ./Starward.LinuxApp`（2026-12-07） |
| F27 | **`MessageWriter` 携带自己的写偏移**：把它当参数传给辅助方法（或塞进 `Action<MessageWriter>` 回调）传的是**副本**，正文写进副本、原 writer 的 `CreateMessage()` 只带表头 → dbus-daemon 收到与签名不符的消息，直接把连接掐掉（客户端看到 `Remote peer disconnected`，服务端连异常都不会抛）。一切 reply 正文必须和 `CreateReplyWriter` 在**同一个作用域**里写完，或改 `ref MessageWriter`（`using` 声明不能取 ref，要用 `using (...)` 块） | `busctl --user call <name> /MenuBar com.canonical.dbusmenu GetLayout iias 0 1 0`（2026-12-07） |
| F28 | 菜单节点在 `av` 里**必须包一层 variant**：先 `WriteSignature("(ia{sv}av)")` 再写 struct；Tmds 没有 `WriteVariant` 的 struct 重载，漏了这层同样被 daemon 掐连接 | 同上，`GetLayout` 能解出 8 行 |
| F29 | 托盘菜单真机闭环：应用在真实会话总线上 `registered=True`，`RegisteredStatusNotifierItems` 里出现本进程条目；点「设置」（id 6）窗口从隐藏状态恢复并跳到设置页（`tray-menu-action.png`），点「退出」（id 8）进程结束，无残留 | `busctl --user call org.kde.StatusNotifierItem-<pid>-1 /MenuBar com.canonical.dbusmenu Event isvu 6 clicked s "" 0`（2026-12-07） |
| F30 | 抽卡链接在游戏目录里就能读出来，不必等 WebView：`<install>/<Game>_Data/webCaches/<ver>/Cache/Cache_Data/data_2` 里从上一次打开记录页留下的 URL 是最新一次的；kernel 侧只按字节找前缀（`https://webstatic.mihoyo.com/hk4e/event/e20190909gacha`）取到 NUL/引号为止。真机读到 1800 字符的链接并成功发起请求，接口回 `authkey timeout`（缓存来自 2026-12-05，早已过期），页面把这种情况显示为「抽卡链接已失效，请在游戏内重新打开抽卡记录页后再读取一次」 | `STARWARD_PROBE=gacha STARWARD_PROBE_SYNC=~/Games/hk4e_cn`（2026-12-07，`gacha-sync.png`） |
| F31 | HYP 登录回调两种形态都能认：`starward-hyp-login://callback?…` 与 `https://hyp-api.mihoyo.com/hyp/hyp-connect:callback?…`（含 `%xx` 解码、`+`→空格、以及 pairs 落在 `#` 之后的形态）。页面自身的 URL 里带着 `hyp-connect` 字样，**不能用 substring 判回调**，必须按 scheme/前缀匹配 | 真机 `STARWARD_PROBE=hyplogin STARWARD_PROBE_CALLBACK=…`，状态行显示「登录成功：已拿到 ticket（12 字符）与 token（4）」（`hyp-login-callback.png`，2026-12-07） |
| F32 | 公告面板不需要 WebResourceRequested：`LocalContentHost` 已有 upstream 反代与源改写，加一个 `StartProxy(upstream)` 纯转发入口即可把 `sdk.mihoyo.com` 的公告页搬到 `127.0.0.1`。**代理-only 时要先判 `_contentRoot is null` 再走 Resolve**，否则 Resolve 抛异常被吞、回 200 空体（`curl` 看到 200/0 字节）。无账号时页面自身显示「暂无公告」，传 uid 才是真列表 | 真机 `STARWARD_PROBE=notices`，`notices-page.png`（2026-12-07） |

---

## 5. 待验证假设（写代码前必须知道的）

| # | 假设 | 状态 | 验证方法 |
|---|---|---|---|
| A1 | 米哈游反作弊两关：wdfldr 缺失 → code 1114；启动者非 `steam.exe` → code 643 | ✅ **已验证（2026-12-06）**：直调 `proton waitforexitandrun` 即由 `steam.exe` 拉起，`game_security_protection.exe` 正常启动，游戏进到协议/登录层，无 1114/643 | `m1-genshin-agreement.png`、F17 |
| A2 | `STEAM_COMPAT_APP_ID` 取值影响 protonfixes 行为 | ✅ **已读源码判定（2026-12-07）**：`proton:1615-1635` 只用它查三张按 appid 的兼容性表（noxalia / nohardwarescheduling / gamedrive），对 hk4e/hkrpg/nap 无命中；`SteamGameId` 另有若干分支但同样是我们之外的 appid。结论：不设、设占位值都不影响这三款游戏 | `sed -n '1605,1640p' …/dwproton/proton` |
| A3 | 同 prefix 已有进程时，反作弊是否拒绝后续启动 | ⏸ **用户裁定不必验证**（2026-12-06）：反作弊已通过，双开属边缘场景，按"启动前检测同 prefix 进程组并提示"处理即可 | — |
| A4 | B 服账号在 `user.reg` 中的键名是否与官服一致 | ✅ **已验证（2026-12-07）**：B 服会话的键名带渠道段 —— `MIHOYOSDK_ADL_PROD_CN_14_0_h4052138443`（官服是 `…_CN_h3123967166`）。`Accounts/WineAccountRegistry.cs` 按渠道前缀解析并在无匹配时回退原键名，真实 `user.reg` 上 capture/apply 字节级无损（`GameAccountTests`） | 真实前缀 `user.reg` + 单测 |
| A5 | 星布谷地（`hyg_cn`）在 dwproton 下可运行 | 未验证 | 单独试跑 |

---

## 6. 缺口台账

| 缺口 | 影响 | 处置 | 状态 |
|---|---|---|---|
| **Uno Linux WebView 子窗口尺寸** | 原以为卡 7 功能 / 183 处引用 | **F20 实测：7.0.65 已正确跟随布局**，无需 fork 修尺寸；①NVIDIA DMABUF 白屏：`WebViewEnvironment.EnsureRenderer()` 在 `Program.Main` 首行调用，按 `/proc/driver/nvidia/version` 判定，用户未设过时**用 `libc setenv` 就地写入**（F26 更正：托管 setter 无效，libc 有效，无需重启）②`WebResourceRequested` 缺实现：改用**本地回环 HTTP 服务**供给虚拟域内容（`https://starward.local/*` → `http://127.0.0.1:<port>/*`），随对应功能（CutsceneResourceWindow、HypLoginWindow）一起落地 | 尺寸：已排除；DMABUF：已生效（闸门通过）；资源拦截：方案已定，待随功能实现 |
| Win2D/ComputeSharp 效果（effect graph、滤镜） | 5 功能 / ~200 处 | SkiaSharp 自绘 + `RuntimeEffect` | 未开始（第二主线） |
| ~~`Tmds.DBus` 高层 `Properties.GetAll` 报 `UnknownMethod`~~ | 托盘 | 已更正：现用 `Tmds.DBus.Protocol 0.95.2` 是同项目的当前 API（低层即正常用法），旧 `0.21.2` 才是 codegen 包 | 结案（非垫片） |
| Uno `Image.NineGrid` 未实现（Uno0001） | 9-slice 显示 | 模板中已移除绑定 | 待上游 |
| portal `GlobalShortcuts` | 全局快捷键 | 依赖合成器 | 未处理 |
| Uno X11 分数缩放 | DPI 显示 | 未验证 | 未处理 |
| 语音包管理 / 文件校验修复 / 安装目录迁移 | 功能完整度 | 排 M2 之后 | 未排 |
| GameInstall 的 `NU1201`（`net11.0-windows7.0`） | 服务层引用 | 改 TFM + 平台条件编译 | 未做 |

---

## 7. 下一步（推荐顺序）

1. ~~`m0-game-launch`：验证 A1~~ ✅ 已完成（F17），反作弊假设成立，运行时不需 Blob 补丁。
2. ~~**dwproton runner 实现**：`ProtonLocator` → `ProtonSession` → `ProcessWatcher` → 端到端~~ ✅ 已完成（F23–F25）。
3. **WebView 收尾**：尺寸缺陷已在 7.0.65 消失（F20），改为①把 `WEBKIT_DISABLE_DMABUF_RENDERER=1` 定为 NVIDIA 默认（已改为进程内 libc setenv，免重启） ②确认 `WebResourceRequested` 缺口的替代路径（脚本桥 + API 直连）③重跑 `m0-webview` 闸门并改写 `m0-desktop.md` 的旧结论。
4. **Skia 重写**：Codec 最小集先行（缩略图/裁剪），完整版随后。

时间线：`tree-58469d481e2bc3dd`（6 组 24 叶子）。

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

截图：`m0-webview.png`（WebView 尺寸缺陷）、`m0-media.png`（libvlc 内嵌）、`m1-shell.png`（外壳）、`m1-genshin-agreement.png`（dwproton 拉起原神过反作弊）。

---

## 2026-12-07（WebResourceResponseReceived：让页面自己的响应回到宿主）

- 缺口：`CoreWebView2.WebResourceResponseReceived` 在 Uno 上不存在，`CoreWebView2WebResourceResponseView`/`EventArgs` 只有空壳；米哈游登录要把 `POST /account/login` 的响应体（stoken）读回来做本机登录，没有这条通道就只能让用户手贴 Cookie。
- 平台事实（WebKitGTK）：`webkit_web_resource_get_data` 是裸异步 API、没有托管封装，`WebKitWebResource` 只暴露 URI 与响应头；`WebKitURISchemeRequest` 只对自定义 scheme 生效；`send-request` 信号在 WebKit2（GTK3）就移除了。**结论：嵌入侧读不到响应体，这条路必须从页面内部走。**
- 做法（Uno 侧，P10）：新增 `ISupportsWebResourceResponseReceived` 能力接口 + `WebResourceResponseInfo` record；`CoreWebView2WebResourceResponseReceivedEventArgs`/`CoreWebView2WebResourceResponseView` 手写实现（`GetContentAsync` 返回 `InMemoryRandomAccessStream`），`CoreWebView2.WebResourceResponseReceived` 首个订阅者调用 `SetWebResourceResponseCapture(true)`。
- 做法（provider 侧）：文档起始注入脚本包装 `window.fetch` 与 `XMLHttpRequest.prototype.open/send`，`loadend`/`then` 时把 `{kind:'__uno_response', url, method, status, headers, body}`（body base64、上限 512KB）发到 `unoWebView`；provider 解析后触发事件，并且**不再把这条消息转发给应用的 `WebMessageReceived`**。`status === 0`（页面取消或无 CORS 的请求）一律丢弃，避免噪音。
- 真机证据：`STARWARD_PROBE=webview STARWARD_WEBRES_LOG=http://127.0.0.1:8731/index.html` 下日志 `[webres] raising 200 GET /api.json (25 bytes)` 与 `… /api.json?xhr=1 (25 bytes)`，两条分别来自 fetch 与 XHR 包装；HYP 登录页运行时 `webres response …` 正常刷出。
- 坑：`dotnet build` 会把 `~/.nuget/packages/uno.winui*` 里的 dll 复制进输出目录，**刷新补丁必须 `tools/build-uno-fork.sh --package`**，否则只有 `bin/` 里那份是新的、下一次构建又被旧包覆盖（这次排查绕了很久）。诊断期间加过 `UNO_WEBRES_DEBUG=1` 开关，打印 `raising <status> <method> <uri> (<n> bytes)`，保留。

## 2026-12-07 · WebView 登录搁置：能力缺口与替代路径

**结论（本机实测 + 上游源码已读）**：HYP 登录页在 WebKitGTK 上跑不通，原因是**平台能力缺口**，不是我们的实现 bug。

- Windows：`src/Starward/Features/Passport/HypLoginWindow.xaml.cs:152` 导航到真实源 `https://hyp-api.mihoyo.com/index.html`，`:149` 挂 `WebResourceRequested`，`:233-260` 仅当 `Assets/Web/hyp_cn/<path>` 存在时用 `CreateWebResourceResponse` 供给本地文件，其余请求**不设响应**→ WebView2 照常走网络。整个过程中 URL 不变，页面与 API（bundle 内写死 `https://hyp-api.mihoyo.com/hyp/hyp-connect`）**同源**，Cookie/Referer/安全上下文都正常。
- WebKitGTK 没有「同 URL 内替换响应」：`send-request` 在 WebKit2 已移除；`WebKitURISchemeRequest` 只对自定义 scheme 生效；`webkit_web_resource_get_data` 只能读已完成资源。只能把请求改写到回环（P1），页面 origin 因此变成 `http://<host>.localhost:<port>`。
- 症状与证据：真机日志 `pageRejection: Network Error`、页面提示「网络请求异常」；`pageError: ReferenceError: Can't find variable: q1`（扫码模块）同源。补 CORS 头（回环回 `Allow-Origin`/`Allow-Credentials`、本地回 `OPTIONS 204`、转发时改写 Origin/Referer）后加载期报错消失，但**登录请求依旧失败**：回环 origin 拿不到真实主机的 Cookie，Referer 也不对，服务端风控拒绝。
- 已排除：`STARWARD_HYP_LIVE=1` 直连真实源 → `404 page not found`（真实站不提供 `/index.html`，本地供给必须存在）；本地响应改内存流 → 整页白屏。

**决定**：WebView 路径搁置，上游 issue 正文写在 `docs/linux-port/webkitgtk-issue.md`（待提交到 bugs.webkit.org，按 feature request：缺少等价于 WebView2 `WebResourceRequested` 的响应替换能力）。验收表 #14 标 ⛔ 并写明替代路径。

**替代路径**：不走 WebView，用 C# 直连 `hyp/hyp-connect` 实现登录（二维码创建/轮询、短信/密码、风控头）。`Starward.Core/Passport/PassportClient.cs` 目前只有 `VerifySession`/`CreateCrossLoginToken`/`CreateAuthTicket`/`ExchangeToken`/`GetBySToken` 等 token 交换，登录端点要自行补。未开工。

**P1 边界**：只适用于不跨源调 API 的页面（整站反代如公告页 ok）；不能当 `SetVirtualHostNameToFolderMapping` 的等价物。已写入 `patches.md`。

## 2026-12-07 · 路线纠偏（重要）：从"重写启动器"回到"移植上游应用层"

**发生了什么**：本轮把原本约定的「路线 A：把上游 `src/Starward/**` 纳入编译」执行成了「路线 B：用 `Starward.Core` 手写一个 Linux 启动器」。量化事实：

| 层 | 规模 | 是否纳入 |
|---|---|---|
| `Starward.Core` / `GameInstall` / `Compat` / `Assets` | 上游 | ✅ 原样引用 |
| `src/Starward/Features/**`（23 目录 + 4 基类 + 88 XAML） | 约 54,800 行 | ❌ **0 文件纳入编译** |
| `src/Starward.Linux`（平台层） | 12,103 行 | 新写（这部分是需要的） |
| `src/Starward.LinuxApp`（界面层） | 4,947 行 | 新写（这部分是偏离） |

**纠偏措施（已落文档）**：

- `docs/linux-port/porting-policy.md`：路线 A 为唯一路线，路线 B 明令禁止；只允许平台缝隙改动；例外必须登记并带回退条件；验收改为以**上游文件**为单位的覆盖率。
- `docs/linux-port/porting-ledger.md`：23 个功能目录 + 4 个基类的台账（当前全部 `未纳入编译`），外加例外表与临时页面清单。
- `AGENTS.md` 新增「移植路线（硬性）」一节，置于「目标与验收」之前。
- `acceptance-table.md` 顶部加声明：本表只回答功能可用性，完成度看台账；现有 ✅/🟡 由手写页面支撑，不等于移植完成。

**可行性事实（决定 A 能否做）**：上游 XAML **没有 Win2D 画布控件**（0 处），Win2D 全在 25 个 code-behind 文件里；88 个 XAML 中 75 个用 `x:Bind`（Uno 支持，需验证边界）；Windows 专属依赖分布 `Vanara` 34 / `Canvas` 25 / `Microsoft.UI.Windowing` 22 / `Windows.Storage` 22 / `AppLifecycle` 5 / `ComputeSharp` 3。

**下一步**：先做一个功能的上游页面在 Uno head 里端到端跑通（建议 `GameSetting`，单页面、无 Win2D、依赖少），用它测出 Uno 吃上游 XAML 的真实坑位，再决定 head 的规模化接入方式。

## 9. 变更日志

### 2026-12-07（WebView2 消息面：补 Uno，不绕路）

- 缺口证据：`src/Uno.UI/Generated/3.0.0.0/Microsoft.Web.WebView2.Core/CoreWebView2.cs` 里 `AddScriptToExecuteOnDocumentCreatedAsync`、`RemoveScriptToExecuteOnDocumentCreated`、`PostWebMessageAsJson`、`PostWebMessageAsString` 全是 `[Uno.NotImplemented]` 桩；provider 只 `RegisterScriptMessageHandler("unoWebView")`，没有 `window.chrome.webview`。
- Uno 侧（fork 提交 `22fe568a`，台账 P9）：新增能力接口 `ISupportsWebMessageApi`（不改 `INativeWebView`，避免打破 Android/Wasm 实现）；`CoreWebView2` 手写四个成员并删掉生成桩；provider 新增 `X11NativeWebView.WebMessageApi.cs` —— 文档起始注入 `chrome.webview` shim（`postMessage` → `webkit.messageHandlers.unoWebView`，宿主 → 页面走 `__dispatch`），`AddScriptToExecuteOnDocumentCreated` 用 `UserScript` + 字典按 id 移除。
- 真机回环（截图 `webview-message.png`）：页面 `shim: window.chrome.webview 已注入`，发送 `{"kind":"query","id":7,"action":"ping"}`，收到宿主回的 `{"kind":"resolve","id":7,"json":"pong"}`。
- 登录页接上游宿主脚本（截图 `hyp-login-host.png`）：`src/Starward.Linux/Passport/hyp-login-host.js` 从 `src/Starward/Features/Passport/HypLoginWindow.xaml.cs` 的 `JsScript`（第 557–680 行）抽出为嵌入资源，`HypHostScript.Text` 读取；`HypLoginPage` 打开 `Settings.IsWebMessageEnabled`、`AddScriptToExecuteOnDocumentCreatedAsync`、`WebMessageReceived` 里实现 `query/getSettings`（回当前 UI 语言）与 `invoke/openInBrowser|exitApp`，其余 `invoke` 记 INFO 忽略。真机日志出现 `hyp login query getSettings -> {"language":"zh-CN"}`、`invoke trackBiz/notifyFEAppInfo/updateRoute`，**页面自己换成了深色登录框**（bundle 的 CSS 生效），说明 `HYPClient`/`CefViewQuery` 已被页面真正调用。
- 坑：`invoke` 的方法名在 `name` 字段（不是 `method`），照上游 `HandleHostInvoke` 读 `node["name"]`。
- 待办：`WebResourceResponseReceived`（上游靠它从 `/account/` 的 POST 响应里取 stoken）在 Uno 里仍是桩，属 P10 候选；真账号登录需要它。


### 2026-12-07（手柄改用 Silk.NET.SDL）

- 新增 `src/Starward.Linux/Gamepad/SdlGamepads.cs`：`SlidGamepad(Index, Name, IsController)` + `List()`/`Default()` + `BeginReading/EndReading`；SDL 负责设备发现、控制器映射与热插拔。
- 删除 `Gamepad/InputDevices.cs`（手写 `/proc/bus/input/devices` 解析 + key 位图编号）与 `Gamepad/InputEventReader.cs`（24 字节事件解码）；`GamepadGuideService` 构造不再要 event 节点，`Handle` 收 `GameControllerButton`（Guide→Guide 和弦，Back/Misc1→Share 和弦）。
- `VirtualKeyboard` 保留（uinput 是内核设施，SDL 无法在窗口外合成按键），事件记录长度改本地 `EventSize = 24`。
- 真机：`tools/virtual-gamepad.py` 起虚拟手柄后，`STARWARD_GAMEPAD=1` 的 `Sdl_reports_a_virtual_gamepad_as_a_controller` 通过；应用日志 `INF gamepad reader started on SDL device 0 (Starward Virtual Pad)`。
- 测试：`STARWARD_UINPUT=1` 的 uinput 往返用例改用 `EVIOCGNAME` 找节点（ioctl 号 `0x80504506`）；全量 **398 绿**。

### 2026-12-07（Launcher 改回依赖 + 依赖补丁台账）

- 新增 `docs/linux-port/patches.md`：依赖补丁台账，登记 P1–P8（Uno WebView 三处、DMABUF、AppLifecycle、Capture、Tmds、Launcher）与四条勘误。
- 删除 `src/Starward.Linux/Interop/OpenUriPortal.cs`；`SettingsPage.xaml.cs`（打开包页、打开数据目录）与 `LauncherPage.xaml.cs`（云游戏）改用 `Windows.System.Launcher.LaunchUriAsync`。理由：Uno 的 Skia 实现（`Launcher.skia.cs:23-31` + `LinuxLauncherExtension.skia.cs`）已覆盖，portal 属应用层绕路。
- 真机：`STARWARD_PROBE=cloud STARWARD_PROBE_CLOUD=1` → `INF opened the cloud game page https://ys.mihoyo.com/cloud/#/download`，msedge 进程 22 个；全量 403 测试绿。


### 2026-12-07 · 抽卡趋势折线图（功能 5 收尾项之一）

- `src/Starward.Linux/Gacha/GachaTrend.cs`：`GachaTrendSeries(int GachaType, IReadOnlyList<int> Days)`（`Total`/`Peak`）、`GachaTrend(DateOnly FirstDay, int Days, IReadOnlyList<GachaTrendSeries> Series)`、`GachaTrendBuilder.Collect(biz, uid, days = 30, today = null)`；SQL 用 `substr(Time, 1, 10)` 分天（`Time` 是 `yyyy-MM-dd HH:mm:ss` 文本，截断即日期），窗口默认 30 天、上限 366 天。**窗口长度必须存在 `GachaTrend.Days` 上**：没有记录时 `Series` 为空，原实现的 `Days => Series[0].Days.Count` 会塌成 0（测试当场抓到）。
- `src/Starward.Linux/Gacha/GachaTrendRenderer.cs`：720×360，一条线一个卡池（6 色轮转）、零点画点、峰值网格线标数、图例带总抽数、页脚注明数据来源；`ChartFonts` 由 `private` 改 `internal` 复用。第一版图例压在横轴上，`FooterHeight` 56→76 后分开。
- 账号卡加「趋势图」按钮（`OnTrendClick` → `TrendAsync`），写 `<data>/gacha-charts/<游戏>-<uid>-trend.png`，状态栏回显天数与总数；探针 `STARWARD_PROBE_TREND=1`。
- 测试 `tests/Starward.Tests/Gacha/GachaTrendTests.cs` 5 例（分天×分池、窗口外/别人的账号被忽略、无记录、上限 366 天、渲染像素对照）；`STARWARD_CHART_PREVIEW=1` 出 `docs/linux-port/gacha-trend.png`。真机（13 条 fixture，301/200 两池）出 `gacha-trend-live.png`。

### 2026-12-07 · 星穹铁道卡池 id 导入保真（功能 5 的一项）

- 旧实现把 hkrpg 的 archive 反序列化成基类 `GachaLogItem`，`item is StarRailGachaItem` 恒为 false，`GachaId` 永远写 0（UIGF 4 里这个字段就是 `gacha_id`，上游 `UIGF4` 导入时缺了会直接抛错）。
- 修法：新增私有 `UigfStarRailArchive`（`List<StarRailGachaItem>`），`WriteStarRail` 直接从这里压平，`gacha_id` 落进 `StarRailGachaItem.GachaId`；文件没有该字段时依然是 0，读作"卡池未知"，不猜。
- 导出侧补回 `gacha_id`（只对 hkrpg 写，其它游戏的 item 不会多出这个键），这样"导入 → 导出"不再丢信息。
- 测试：`UigfImporterTests` 加 2 例（带 id 保真、缺字段为 0），`UigfExporterTests` 加 1 例（hkrpg 有 `gacha_id`、hk4e 没有）。

### 2026-12-07 · 第二窗口内的 WebView（功能 22 收口）

- 之前 ViewHost 只验证了"第二个窗口能显示同一页"，窗口里的 WebView 内容一直挂着。这次用 `STARWARD_PROBE=window-webview` 开一个 `SecondaryWindow` 装 `HypLoginPage`：SDK 页面在第二窗口里正常渲染（截图 `second-window-webview.png`），说明 WebView host 不绑主窗口。
- 截图左上角同时出现 MangoHud 叠加层——宿主的 `MANGOHUD=1` 直接透传到了子进程，HUD 通路因此也顺带被证实。
- 功能 22 记 ✅。

### 2026-12-07 · 安装栈直接复用上游并跑通下载阶段（功能 7）

- 推翻旧结论：`Starward.GameInstall` **能在 Linux 上编译**（0 错；csproj 里 `EnableWindowsTargeting` 注释本就写着"Windows API 只做运行时守卫，库必须能在 Linux 构建"）。因此不再重写安装栈，改为 `ProjectReference` 直接托管。
- 新增 `src/Starward.Linux/GameInstall/GameInstallHost.cs`（DI 容器：`AddLogging` 桥到我们的 `Logger`、`AddHttpClient`、`AddFusionCache`、`AddStarwardGameInstall`，并把 FusionCache/HttpClient 的日志压到 Warning，否则每条缓存操作一行把管线日志埋掉）与 `InstallService.cs`（`InitializeAsync` / `StartAsync` / `PrepareAsync` / `Pause` / `Stop` / `Find` / `All`，`InstallSnapshot.Describe()` 生成进度行文本）。
- 三个集成坑（都曾让测试红）：`LauncherConfig` 无法由 GameId 推导，必须先 `UpdateLauncherClientMapAsync`；`HoYoPlayService` 是 **scoped**，建映射与读映射必须同一个 scope；`StartOrContinueTask` 在无 context 时**只返回 `Stop`、不执行**，要先 `CreateContextAsync`。
- 启动器页接上「安装到 + 安装/更新 + 暂停 + 停止 + 进度行」。**UI 线程上不能用 `GetAwaiter().GetResult()` 等初始化**（异步续体回不到 UI 线程 → 点了没反应、日志无 `install started`），改成 `async void` + `await`。
- 真机（2026-12-07，`STARWARD_PROBE=install`，目标 `<tmp>/inst-t/target`）：`install launcher map ready: jGHBHlcOq1, VYTpXlbWo8` → `install started for hk4e_cn` → `[PrepareStep] Prepare install task, path: /tmp/inst-t/target, audio: Chinese, category: CATEGORY_SCENARIO_FULL.` → `[GameChannelSdkStep] SDK resource is null, skip.` → `[ChunkInstallStep] Start downloading 2974 chunk files, network: 146431312377 bytes, storage: 150369157764 bytes.`，35 s 落盘 331 MB，进度行 `Downloading · 0.2% · 235.1 MiB/136.37 GiB`（截图 `install-page.png`）。
- 卸载也接上了：`InstallService.UninstallAsync(game, installPath, screenshotPath?, screenshotBackupPath?)` 走上游 `UninstallGameRunner.UninstallGameAsync`（含"不许删盘根"的守卫），启动器页「卸载」按钮带确认对话框；`UninstallTests` 3 例（删干净/截图先备份到指定目录/目录不存在时报错不抛），并在应用进程里探针实测：`[GameInstallRunner] Start to uninstall game (hk4e_cn-1Z8W5NHUQb)` → `Finished` → 目录真的没了。
- 未做完：146 GB 全流程没跑（解包/校验/完整性修复/语音包/目录迁移/卸载都还没在 Linux 上验），因此行 7 仍记 🟡。

### 2026-12-07 · 游戏图标来自启动器 API（功能 3）

- 上游事实：图标不在安装包，也不在仓库里，只由启动器 API 的 `display.icon.url` 提供；`GameInfo : GameId`，`GameBiz` 是 `GameBiz` 类型不是字符串，图标在 `Display.Icon`。
- 新增 `src/Starward.Linux/Games/GameIconService.cs`：`PathFor(biz)` → `<data>/icons/<biz>.png`；`Cached(biz)`；`GetAsync(GameInfo)` 按 md5 旁车判新旧（API 多数图标不带 md5 → 回退用写入字节的 md5 作旁车）、临时文件 + `File.Move(overwrite)`、`HttpRequestException/TaskCanceledException/IOException` 只 WARN 返回旧值；`RefreshAllAsync(client)` 遍历 `GetGameInfoAsync()`；`HashAsync(path)`。
- 真机（`STARWARD_LIVE=1`）：五个游戏各下到 96×96 PNG（hk4e_cn 17,141 B / bh3_cn / hkrpg_cn / nap_cn / hyg_cn），`SKBitmap.Decode` 正常。
- 启动器详情区：`Border`(48×48 圆角) 包 `Image`，`ShowGameIconAsync(game)` 先取缓存、没有就现拉一次，并且**下载回来时再校验一次选中项仍是该游戏**；成功记 `INF showed the icon for <biz> (N bytes)`。截图 `docs/linux-port/launcher-icon.png`。
- 踩坑：Uno 的 `Image` 没有 `CornerRadius`（UXAML0001）→ 套 `Border`；`BitmapImage` 在 `Microsoft.UI.Xaml.Media.Imaging`，喂流用 `File.OpenRead(...).AsRandomAccessStream()`；测试里手写的一像素 PNG base64 解不出来（`SKBitmap.Decode` 返回 null）→ 改成用 SkiaSharp 现编码 2×2 PNG。

### 2026-12-07 · 虚拟手柄验证设备发现与事件解码（功能 12）

- 新增 `tools/virtual-gamepad.py`（`uv run --with evdev`，`UInput` 注册 `Starward Virtual Pad`，含 BTN_SOUTH/EAST/WEST/NORTH/TL/TR/SELECT/START 与 ABS_X/Y，注册 2 s 后按一次 BTN_SOUTH 再松开）。
- 新增 `tests/Starward.Tests/Gamepad/GamepadDeviceTests.cs`，`STARWARD_GAMEPAD=1` 门控：启 fixture → 10 s 内等 `InputDevices.Gamepads()` 出现该设备 → 直接 `Libc.open` 事件节点、`Libc.read` 24 字节记录、`InputEventReader.ReadAll` 解码 → 断言存在 `Type=Key Code=0x130 Value=1`。真机通过（15 s，含 fixture 启停）。
- 结论：`/proc/bus/input/devices` 解析、手柄判定、事件节点定位、`struct input_event` 解码四条链路都有真设备级证据；键盘回放仍只有单测层面的注册证据。

### 2026-12-07 · 云游戏入口真机验证（功能 2）

- 加探针 `STARWARD_PROBE=cloud` + `STARWARD_PROBE_CLOUD=1`：页面先带 `GameBiz.hk4e_cn` 导航（否则 `CurrentGameBiz` 为空、按钮回调直接 return），2.5 s 后直接调 `OnCloudGameClick`。
- 结果：`OpenUriPortal` 走 `org.freedesktop.portal.OpenURI` 成功，日志 `INF opened the cloud game page https://ys.mihoyo.com/cloud/#/download`；本机默认浏览器 `microsoft-edge.desktop`，进程里出现 `msedge`。功能 2 从 🟡 改 ✅（网页版；云客户端在 Linux 不存在，`/proc` 探测恒 false 是平台事实）。
- 顺手在成功路径补了一行 `Logger.Info`，此前只记失败。

### 2026-12-07 · 功能 11 收口口径
- 音频音量四键在 `GameSettingService.cs:20-23` 只有常量声明、无任何读写方法，取值语义（0–10 还是浮点）未知，故不实现——按项目纪律「不发明上游没有的行为」。
- 因此功能 11 剩余只有两项，都不由本机决定：HDR 亮度曲线要 jxrlib（未装）；界面内切换要在真实前缀下跑一次游戏（本机前缀是我为了读注册表拷进去的 AAGL 副本，没有对应客户端目录）。

## 2026-12-07 · 画面设置（功能 11 的第二组）

- 追加 HDR 开关：`WINDOWS_HDR_ON_h3132281285`（原神专有，1 开 / 0 关），值不存在时读作 null（`GetHdr`），界面按 `SupportsHdr` 显示勾选框、默认不勾。HDR 亮度曲线是另一个文件（jxr + `GetGenshinHDRLuminance`），不做。单测补 1 例（共 10 例，全量 **382 绿**）。

- `src/Starward.Linux/GameSetting/GraphicsSetting.cs`：键名照抄上游 `GameSettingService`——原神写 `Screenmanager Is Fullscreen mode_h3981298716` / `Screenmanager Resolution Width_h182942802` / `… Height_h2627697771` 三个 DWORD；星铁与绝区零共用后两个宽度键但全屏键是 `Screenmanager Fullscreen mode_h3630240806`（1 全屏 / 3 窗口），并各有一份 JSON blob（`GraphicsSettings_PCResolution_h431323223`、崩坏的 `GENERAL_DATA_V2_ScreenSettingData_h1916288658`）；星铁帧率在 `GraphicsSettings_Model_h2986158309` 的 `FPS` 字段，写它必须同时把 `GraphicsSettings_GraphicsQuality_h523255858` 置 0，否则游戏忽略。
- 启动器页新增「窗口 宽 × 高 全屏 (星铁帧率) 保存画面设置」，读不到前缀时置灰并提示先启动一次。
- 单测 `tests/Starward.Tests/GameSetting/GraphicsSettingTests.cs`（9 例，写→`Serialize()`→重新 `Parse()` 再读，覆盖原神三 DWORD、星铁 blob 优先与 1/3 映射、绝区零、空前缀、不支持的游戏、帧率缺省 60、写帧率清画质预设、保留 blob 其它键）；全量 **381 绿**。
- 真机（F36）：把 AAGL 的 1,543,004 字节 `user.reg` 放进 `prefixes/hk4e_cn/pfx/`，界面显示 `当前：1920 × 1080 · 全屏`；按保存写入 2560×1440 窗口后，文件里 `00000a00` / `000005a0` / `00000000` 三个值正确，`Software\miHoYo\原神` 之外的节（`空荧酒馆\Map`）未被动。截图 `docs/linux-port/launcher-graphics.png`。

## 2026-12-07 · 抽卡五星记录（垫抽）

- `src/Starward.Linux/Gacha/GachaPity.cs`：读某账号全部抽卡行，按 `(GachaType, Time, Id)` 升序分池遍历，每个五星记下「第几抽」，并给出该池均抽与当前垫抽（`CurrentPity`）。不跨池累计——保底只在单池内有意义。
- 页面 `Pages/GachaPage.xaml(.cs)`：账号卡新增「五星记录」按钮，点开在下方列出各池五星清单（时间、名称、第几抽）；账号卡改成上下两段布局，修掉文字被按钮挤掉尾字符的裁剪。
- 单测 `tests/Starward.Tests/Gacha/GachaPityTests.cs`（5 例：逐抽标注、尾部垫抽、分池隔离、账号隔离、空表）；全量 **372 绿**。
- 截图 `docs/linux-port/gacha-pity.png`（示例数据 8 条、两个池）。
- 口径：只统计数据库里已有的抽数，缺失的历史抽不补，所以第一个五星的「第几抽」是本地记录的相对值。

**2026-12-07**

**2026-12-07（游戏公告面板）**

- `Pages/NoticesPage.xaml(.cs)`：把官方 SDK 公告页（`GameNoticeClient.GetGameNoticeUrl` 生成的整条 URL）拆成 upstream + 相对路径，`LocalContentHost.StartProxy(upstream)` 起回环转发，WebView 指向 `127.0.0.1:<port>/hk4e/announcement/index.html?…`。有账号时把 uid 填进 query，没有就按 0（页面自己显示「暂无公告」）。
- `LocalContentHost` 两处改动：`StartCore` 拆出、`StartProxy` 纯转发；`RespondAsync` 在 `_contentRoot is null` 时直接转发——否则 Resolve 抛的异常被兜住、回 200 空体（curl 侧表现为 `200 0`）。
- 真机截图 `docs/linux-port/notices-page.png`（页面框架与外框都出来了）。全量单测 348 绿。

**2026-12-07（HYP 登录回调）**

- `src/Starward.Linux/Passport/HypLoginCallback.cs`：`HypLoginCallbackParser.IsCallback` / `Parse` → `HypLoginCallback(LoginTicket, TokenId, TokenType)`，`HasToken`。原先页面用 `uri.Contains("hyp-connect")` 判回调——页面自己的地址里就含这个词，第一次导航就会误判；现在只认自定义 scheme 前缀与服务回调前缀。
- 回调在页面里的落地：`HypLoginPage.OnNavigationStarting` 只做判定与报数，token 交换留给账号层；`ProbeCallback` 让无账号也能截到这条状态（`docs/linux-port/hyp-login-callback.png`）。
- 回归 `tests/Starward.Tests/Passport/HypLoginCallbackTests.cs`（6 例：scheme 形态、https 形态、页面自身 URL 不算、缺 ticket、percent 解码、fragment 形态）。全量单测 348 绿。

**2026-12-07（抽卡链接与同步）**

- 功能 5 的另一半：`src/Starward.Linux/Gacha/GachaUrlReader.cs` 从游戏目录的 CEF 缓存里取回上一次打开抽卡记录页时留下的 URL（按版本目录取最新、按字节找前缀、读到 NUL/引号为止），`src/Starward.Linux/Gacha/GachaFetchService.cs` 用 Core 的 `GenshinGachaClient`/`StarRailGachaClient`/`ZZZGachaClient` 逐类拉取，结果经 `UigfImporter.Save` 写进同一批表（Star Rail 保留 banner id）。页面新增「从游戏缓存读取链接」卡片，默认填当前游戏的 `~/Games/<gameId>`。
- 真机（F30）：读到 1800 字符的真实链接并发起请求，接口判 `authkey timeout`（缓存是 12-05 的），页面给出「在游戏内重新打开抽卡记录页」的提示——这条路径与"链接失效"分支都验证过了，**尚未拿到一条新记录**（本机没有新鲜 authkey）。
- 回归 `tests/Starward.Tests/Gacha/GachaFetchTests.cs`（7 例：缓存选新、字节截断、多次出现取最后、无缓存、整页入库、重复同步不增行、过期提示）。全量单测 342 绿。

**2026-12-07（托盘右键菜单）**

- 功能 22 ViewHost 的最后一块缺口补上：`src/Starward.Linux/Tray/DbusMenuHost.cs` 实现 `com.canonical.dbusmenu`（GetLayout / GetProperty / GetGroupProperties / Event / EventGroup / AboutToShow / AboutToShowGroup / Properties.Get+GetAll+Set / Introspect，Version=3）。菜单项由 `MenuItem(Id, Label, Action)` 描述，分隔符走 `MenuItem.Separator(id)`；`App.BuildTrayMenu()` 给出 8 行：打开 / 抽卡记录 / 战绩 / 运行环境 / 设置 / 退出。
- 两个致命坑都是同一个根因（F27、F28）：`MessageWriter` 是携带写偏移的 ref struct，交给辅助方法或回调就变成"写进副本、原 writer 只发表头"，daemon 校验不符后直接断连；`av` 里的节点还要先写 variant 签名。写法统一成"同一作用域写完正文"。
- 真机验收（F29）：真实会话总线上 `registered=True`，面板侧 `GetLayout` 能解出全部 8 行与中文标签；点「设置」跳转、点「退出」退出进程。截图 `tray-menu-action.png`。
- 回归 `tests/Starward.Tests/Tray/DbusMenuHostTests.cs`（5 例，其中 3 例走真实总线，`STARWARD_DBUS=1` 门控）。全量单测 335 绿。

**2026-12-07（手柄按键）**

- 功能 12 GamepadControl 落地：Windows 那边是 GameInput + GameInput 运行时 + `H.InputSimulator`，这里换成"内核进、内核出"——`/proc/bus/input/devices` 找手柄、`/dev/input/eventN` 读事件、`/dev/uinput` 发按键，零依赖。文件：`src/Starward.Linux/Gamepad/{InputDevices,InputEventReader,VirtualKeyboard,GamepadGuideService,GamepadHost,Libc}.cs`。
- **实测坑 1（设备判定）**：`ydotoold virtual device`（我做注入用的守护进程建的那个）在按键位图里声明了**整个键盘+手柄区间**，只按"有 BTN_SOUTH/BTN_EAST"判定会把它当手柄接管。改成"有面键且**没有 KEY_A**"，并写了回归 `A_virtual_device_that_claims_every_key_is_not_a_gamepad`。
- **实测坑 2（读自己的虚拟设备）**：合成设备刚创建，会话里的 libinput 就会打开它并读走事件，我们的 `read` 只能拿到 `-1/EAGAIN`。所以"发一个键再从同一设备读回来"这种断言在活动会话里不可靠；改成用 `EVIOCGBIT(EV_KEY)`（evtest 同一手段）核对内核确实登记了该键码。
- **实测坑 3（阻塞读）**：event 节点上阻塞 `read` 永不返回（空闲时就挂着），必须 `O_NONBLOCK` + 轮询；`RandomAccess`/`pread` 对字符设备根本是另一个调用，不能用在事件流上。`Internal` 的 `Libc` 走 `LibraryImport`，测试项目要开 `AllowUnsafeBlocks`（生成代码用指针）。
- `GamepadSettings` 存 KVT 三行（`Gamepad.Enabled`/`GuideKeys`/`ShareKeys`），默认 `meta` / `print`；设置页「手柄」区显示检测到的设备名、两个组合键输入框和保存（截图 `gamepad-settings.png`）。设备消失时 `GamepadHost.LastError` 记录原因，不再产生未观察的 Task 异常。
- 未验证：**真手柄**（本机没有）——按键到桌面是否被接受、Guide 是否真能唤出启动器。热插拔未做。
- 单测 330 绿。

**2026-12-07（语音语言）**

- 新增 `src/Starward.Linux/GameSetting/VoiceLanguageSetting.cs`：`VoiceLanguage{Chinese=0,English=1,Japanese=2,Korean=3}`、`IsSupported`、`KeyPath`（去掉 `HKEY_CURRENT_USER\` 前缀）、`Get`/`Set`（`WineRegistryFile`）。原神是 `GENERAL_DATA_h2389025596` 里的 `deviceVoiceLanguageType`（改写时保留其余 JSON 键），星铁是 `LanguageSettings_LocalAudioLanguage_h882585060` 的 `cn/en/jp/kr` 文本，绝区零两处都没有 → 明确不支持，不猜键名。
- 启动器页新增「语音语言」下拉：读 `prefixes/<gameId>/pfx/user.reg`；前缀不存在时提示"启动一次后再来设置"（截图 `voice-language.png` 即此状态）；写入前用 `ProcessWatcher.IsRunningAsync` 拦住运行中的游戏（wine 退出时会整份重写 user.reg，会在它下面把改动吞掉）。
- **实测事实（2026-12-07，本机真 wine）**：用 dwproton 的 `files/bin/wine` 建临时前缀、往 `user.reg` 塞一条 400 字节**单行**逗号分隔 hex 值，`wine reg query` 原样读回（末尾标记 `TAILMARK` 的十六进制可见）——所以我们改写的二进制值不按 wine 的 `,\` 折行也不影响 wine 解析；字节级一致只在"不动该值"时成立。
- 单测 `VoiceLanguageSettingTests` 8 例：JSON 读、改写保留其余键、坏 JSON 兜底、星铁字符串、未知值返回 null、不支持的游戏、key path 跟渠道走、真实 1.5 MB AAGL 前缀改写后重解析（98 个节全部仍可取回 + 新值生效）。全量 312 绿。

**2026-12-07（安装/更新计划）**

- 新增 `src/Starward.Linux/GameInstall/GameInstallPlanner.cs`：`GameInstallPlan(GameBiz, InstalledVersion, TargetVersion, PredownloadVersion, DownloadBytes, InstallBytes, DiskFreeBytes, IsPatch)` + `IsFreshInstall`/`IsUpToDate`/`IsInstalledNewer`/`HasPredownload`/`EnoughSpace`/`Describe()`/`Compare()`。数据源是 `HoYoPlayClient.GetGamePackageAsync` + 本地 `config.ini` 的 `game_version`；有匹配 `RequiredClientVersion` 的补丁就用补丁，否则完整包。
- **新事实（本机实测，2026-12-07）**：国服官方包信息里 原神 = 5.5.0、绝区零 = 3.2.0，而本机 `~/Games` 的客户端写的是 7.2.0 / 3.4.0 —— **渠道客户端（B 服）与官方包的版本号不是同一套编号**。因此计划里加了 `IsInstalledNewer`，本地更新时报「本地 X 高于官方 Y（渠道客户端），不在这条路径更新」，不把用户引向降级。截图 `install-plan.png`。
- `Starward.GameInstall`（上游）**不能直接引用**：`net11.0` 但用了 `Vanara.PInvoke`，Linux 跑不了；Sophon 下载/校验/解包只能重写，已列入验收表第 7 行缺口。
- 启动器页详情区加「检查更新」+ 结果文本；`GameId.FromGameBiz(new GameBiz(...))` 拿到真正的 store id（现造 id 会得到「服务端没有 … 的安装包信息」）。
- 单测 `GameInstallPlannerTests` 13 例（含 `STARWARD_LIVE=1` 门控真机拉包，实测 40 GiB 级完整包）；全量 304 绿。

**2026-12-07（战绩页）**

- 新增 `src/Starward.Linux/GameRecord/GameRecordService.cs`：三游戏的「角色列表 + 实时便笺」，走 `Starward.Core.GameRecord` 的 Hyperion（国服/B 服）与 Hoyolab（国际服）客户端；设备指纹存 KVT `GameRecord.DeviceInfo`，损坏时重随机；`miHoYoApiException` 统一包成 `GameRecordException`，消息用 API 原文（先前重复追加 `(-100)` 已修）。
- 新增 `src/Starward.LinuxApp/Pages/GameRecordPage.xaml(.cs)`：Cookie 输入 → 角色列表（昵称/等级/区服/UID）→ 便笺（三游戏各自字段），导航「战绩」入口 + `STARWARD_PROBE=record`（配 `STARWARD_PROBE_COOKIE`）。
- 单测 `GameRecordServiceTests` 11 例，其中 `STARWARD_RECORD=1` 门控的真机用例证明 Cookie 头 + 设备指纹 + 错误映射整条链路可用（无效 Cookie 得到 `(-100)`）；全量 291 绿。截图 `game-record.png`。
- 缺口（写进验收表第 10 行）：真实账号下的角色列表/便笺未跑；深境螺旋/模拟宇宙/式舆等分栏详情未迁。

- **抽卡统计图（功能 5 的第二半）**：`src/Starward.Linux/Gacha/GachaStatistics.cs`（`GachaBucket(Uid, GachaType, Total, FiveStar, FourStar)` + `PullsPerFiveStar`、`GachaSummary.Buckets/Uids/Total/ForUid`、`GachaStatistics.TableFor(GameBiz)`/`Collect(GameBiz|string table, uids?)`，SQL 里 `CAST(GachaType AS INTEGER)` 分组、`CAST(RankType AS INTEGER) >= 5` 记五星——导入器把 rank_type 存成文本，不能靠隐式亲和力）+ `src/Starward.Linux/Gacha/GachaChartRenderer.cs`（720 宽横向条形图，Skia 重画；右侧预留 230px 放"抽数"和"五星 N · 均 X 抽"，否则长条会把两段文字压在一起——第一版就是这么翻车的）+ `GachaPoolName`（按 game 映射 100/200/301/302/400、1/2/11/12、1/2/3/5，未知 id 显示"N 号卡池"）。
  - 页面：`GachaPage` 每个账号行加「统计图」按钮（`Tag="{Binding}"` 传整行，`OnChartClick` → `ChartAsync`），图写 `<data>/Starward/gacha-charts/<游戏>-<uid>.png`，状态栏回显完整路径。应用内实测：导入 25 条 → 点按钮 → 生成 720×228 PNG（`docs/linux-port/gacha-chart-live.png`、页面 `gacha-chart-page.png`）。
  - 单测 `tests/Starward.Tests/Gacha/GachaStatisticsTests.cs` 7 例（分池计数、无五星时均抽为 null、多账号隔离、图有/无条形像素对照、卡池名映射与回退、未知游戏抛 `NotSupportedException`、`STARWARD_CHART_PREVIEW` 门控出图）。全量 **280 绿**。
  - 交互教训：Uno/XWayland 窗口上 **xdotool 合成的点击不生效**（点「统计图」没反应、无异常日志）；改用 kwin-mcp 的 EIS 点击（`session_connect` + `screenshot` 取 logical 坐标 + `mouse_click`）第一次点也是聚焦、第二次才真正触发。窗口尺寸用 `xdotool windowsize` 放大后 KWin 报告的 frame 仍是旧的，坐标要以 kwin-mcp 截图为准。
- **设置页补齐「数据与日志」**：路径展示（数据/日志/数据库）+ 打开数据目录 + 打开日志目录 + 备份数据库（`StarwardDatabase.BackupDatabase`，SQLite backup API，已有单测 `Backup_produces_an_openable_copy`）。打开目录走 portal `OpenUriPortal`（需要自建 `DBusConnection`，签名是 `(connection, uri, timeout?, ct)`，传 `new Uri(path).AbsoluteUri`）；portal 缺失只记 WARN，不弹错。
  - 无指针验证：`STARWARD_PROBE=settings` 现在除了检查更新与注册，还会 `SettingsScroll.ChangeView(null, double.MaxValue, null)` 滚到底，截图可见新分区（`settings-data.png`）。
  - 修掉"当前版本：dev"：**Uno.Sdk 把三个版本特性生成器都关掉了**（`GenerateAssemblyVersionAttribute` / `FileVersion` / `InformationalVersion` = false，因为它打包时注入版本），所以 `<Version>` 写了也不进程序集。在 `Starward.LinuxApp.csproj` 里显式置 true，并把 `Version` 定为 `0.1.0`、`IncludeSourceRevisionInInformationalVersion=false`。启动日志现在有 `version=0.1.0.0` 可核。
- **WebView 闸门复验通过（wv-gate）**：`STARWARD_PROBE=webview` → 应用自检到 `WEBKIT_DISABLE_DMABUF_RENDERER` 缺失就把自己带该变量重启（`src/Starward.Linux/Interop/WebViewEnvironment.cs:16` 的 `DmaBufSwitch`），随后回环 HTTP（`127.0.0.1:40457`）供页、WebKitGTK 渲染：**中文正常、三色块正常、布局无裁切**，截图 `webview-gate.png`。结论：不是宿主机缺陷，是 WebKitGTK 的 DMABUF 渲染器与本机 GPU 栈不兼容，用开关规避即可——**不需要 fork Uno host**（推翻早前"必须修 host"的判断）。
  - 判据边界：闸门证明的是"WebKitGTK 能在 Uno 的 Skia 窗口里正确显示内容"，不是"米哈游页面的脚本/网络请求都能跑"。真页面（登录、抽卡记录）还要逐页验。
- **HYP 登录页落地（功能 13 的一半）**：`src/Starward.LinuxApp/Pages/HypLoginPage.xaml(.cs)`，`STARWARD_PROBE=hyplogin` 可截。
  - 内容来源：`Starward.Assets 0.7.1` NuGet 里的 `Assets/Web/hyp_cn`（5.2 MB 签名 JS，Windows 版就是它），由 `LocalContentHost` 回环供给，不再依赖 `WebResourceRequested` 虚拟主机。
  - **关键突破：回环 HTTP + 反代 + 源改写**。`LocalContentHost.Start(root, upstream: "https://hyp-api.mihoyo.com")` 新增两份能力：①没有本地文件的路径原样反代到 upstream（`ProxyAsync`，逐跳头过滤）；②供给 `.html/.js/.css/.json` 时把 `upstream` 的 origin 字面替换成回环 origin。原因：bundle 里的 API 是**绝对地址** `https://hyp-api.mihoyo.com/hyp/hyp-connect/...`（`main_1_20_2_cn_*.js`），从 `127.0.0.1` 直连必然跨域失败——只反代不改写时页面报"网络请求异常"；改写后**登录页完整渲染**（游戏卡片、星布谷地、崩坏 art、预约角标），说明 API 数据已取回，截图 `hyp-login.png`。
  - 回调：`schema=starward-hyp-login` 是页面自己的查询参数，**用 `uri.StartsWith("starward-hyp-login:")` 判**，不能用 `Contains`（首次导航就会误命中）。注：Uno 的 `WebView2` 控制级 `NavigationStarting` 事件存在，`args` 有 `Uri`（未验证有 `Cancel`，本轮没用到）。
  - 未验证：真正的账号登录→回调带 token 这一步没跑（需要账号）；`loginThirdparty` 第三方登录、`deviceFp` 真实性都没做，用的是占位值 `starward-linux`。
- **A4 已验证（B 服账号键名）**：真实 B 服前缀 `~/.local/share/anime-game-launcher/prefix/user.reg`（1,543,004 字节）里 `[Software\miHoYo\原神]` 同时存在两个会话块——`MIHOYOSDK_ADL_PROD_CN_h3123967166`（官服）与 **`MIHOYOSDK_ADL_PROD_CN_14_0_h4052138443`（B 服，渠道段进了键名）**。原实现只认官服名字 → B 服会读到官服会话。已改 `WineAccountRegistry.ResolveAdlName(section, biz)`：global 走 `_OVERSEA`；bilibili 优先 `MIHOYOSDK_ADL_PROD_CN_14_`，其次 CN 前缀，最后精确名；其余走 CN。实测 uid=501051152、sha 与 `_14_0_` 块一致、capture→apply 后 `Serialize()` 与原文逐字节相同。测试 `BilibiliAdlKeyTests`（3 例：B 服取渠道块、官服取官块、缺块回退）。
- **A2 已补证据**：`ProcessWatcherTests.IsRunningAsync_sees_a_live_process_that_belongs_to_the_prefix`——真起 `/bin/sleep 30` 带 `WINEPREFIX`，`IsRunningAsync(prefix)` 必须为真、相邻 prefix 必须为假。启动器 `LaunchAsync` 用它拒绝同 prefix 并发启动。
- **设置「启动与记录」+ 关闭到托盘**：`src/Starward.Linux/Settings/AppSettings.cs`（KVT 键 `Settings.*`，`PlayTimeDayStartHour` 0–23 默认 4、`CloseWindow` Exit/MinimizeToTray）。`MainWindow` 挂 `AppWindow.Closing`——托盘注册成功且选了最小化时才 `args.Cancel = true` + `Hide()`，否则放行关闭（没有托盘就再也叫不回来）。`App.TrayRegistered` + `TrayAvailabilityChanged` 事件解决"页面先于托盘注册完成"的时序问题（实测日志 `tray registered=True name=org.kde.StatusNotifierItem-199022-1`，截图 `settings-behaviour.png`）。
- **游玩时长日切分**：`PlayTimeService.DayStartHour`（0–23，内部取负位移）——跨切分点的会话按日切片分配，与上游 `PlayTimeStatsDialog` 口径一致（上游 `+dayStartHour` 后再取日期，等价于我们的 `-hour`）。启动器加「游玩时长」摘要（总计 + 今日，读设置值）。
- **功能 7 GameInstall · 安装信息（只读）**：`src/Starward.Linux/Games/InstallPlanner.cs` —— `InstallArchive(Url, Md5, Size, DecompressedSize, IsAudio, Language)`、`InstallPlan(GameBiz, Version, Archives, DownloadBytes, RequiredBytes)`、`Build(GamePackage, GameBiz, includeAudio=false, preDownload=false)`（语音包默认排除；缺 `Major` 抛 `InvalidOperationException` 说明只能增量）、`FreeBytes(dir)`（向上找存在的父目录再问 `DriveInfo`）、`HasRoom(plan, dir, reserveBytes=512MB)`。启动器新增「安装信息」按钮：走 `CoreClientFactory.CreateHoYoPlayClient` → `GetGamePackageAsync` → 计划，真机实测原神 5.5.0 `8 个压缩包 / 下载 74.6 G / 解压 149.3 G / 剩余 430.2 G`（截图 `install-plan.png`）。**只做元数据，不下载不落盘**；实际安装流水线（Sophon chunk 下载、断点续传、校验修复）仍是缺口。
- **云游戏（功能 2）落地**：`src/Starward.Linux/Games/CloudGameService.cs` —— `GetDownloadUrl(gameBiz)`（hk4e_cn/hk4e_global/nap_cn 三条，其余 null）、`IsRunning/FindProcessId` 扫 `/proc/*/comm` 按 15 字符前缀匹配（内核截断，云客户端名字都超 15 字符）。启动器按钮「云游戏」按游戏启停，点击走 portal `OpenURI` 打开网页；没有云端的游戏按钮置灰。7 例单测（三条 URL、三种无云端游戏、无云端游戏永不报运行中）。
- **顺手修的布局 bug**：切服/自助查询/独立窗口/云游戏四个按钮原本挤在 `ChannelText` 同一行，1024 宽窗口下最后两个被窗口右边缘裁掉（不是隐藏，是溢出）。改成标签下方 2×2 `Grid`，截图 `cloud-game.png`。
  - 另加了探针能力：`STARWARD_PROBE=cloud` 复用启动器，`STARWARD_PROBE_OFFSET=<px>` 指定滚动位置（默认到底），否则看不到中部区块。
- **抽卡导入落地（功能 5 的一半）**：`src/Starward.Linux/Gacha/UigfImporter.cs` —— UIGF v4 四个品类（`hk4e`/`hkrpg`/`nap`/`hk4e_ugc`）写进本地四张表，`INSERT OR REPLACE` 按 `(uid,id)`，重复导入不增行、新文件纠正旧行。7 例单测（幂等/纠正/缺 uid 跳过/未知键忽略/非 JSON 报错/路径不存在）。
  - **UIGF 的事实**：uid 与 lang 挂在 archive 上、不在 item 上（第一版按 item 取 uid 过滤成 0 条，是测试抓出来的）；星穹铁道表多一列 `GachaId NOT NULL`，UIGF 没有这个字段，导入记 0 = "卡池未知"，写进页面说明。
  - `GachaPage` 从空壳换成「路径输入 + 导入 + 账号列表（按 uid 聚合，含五星数）」，app 内实测导入 3 条（截图 `gacha-import.png`）；`STARWARD_PROBE=gacha` + `STARWARD_PROBE_UIGF` 可无指针复现。
  - **导出**：`src/Starward.Linux/Gacha/UigfExporter.cs` —— v4 输出（`info` 带 `export_timestamp`/`export_app`/`version=v4.2`），`id`/`gacha_type`/`uid` 一律写成字符串（各家解析器都这么吃），按时间倒序；支持只导指定 uid。4 例单测含**往返**（导出→清库→导入，记录与时间戳一致）。
  - 踩坑：Dapper 无法物化 `record`（`INTEGER` 是 Int64，与 `int` 构造参数不匹配，报 "parameterless default constructor or one matching signature"）→ 导出用的行类型改成可写 `class`。
  - 未做：抽卡链接读取（WebView 主线）、统计图。
- **22 ViewHost 多视图落地**：`src/Starward.LinuxApp/SecondaryWindow.cs` —— 一个 `Frame` 一个窗口，`Open(pageType, parameter, title)` 用**与窗口内导航完全相同的参数**，页面分不出被放进了哪个窗口。启动器新增「独立窗口」按钮；`STARWARD_PROBE=window` 自动开第二窗口。实测同一进程出现两个顶层窗口（`Starward`、`Starward · 原神`），第二个窗口独立渲染正常（截图 `second-window.png`）。Uno 7 + X11 支持多 `Window`，这条以前没验证过。
  - 页面按导航参数预选游戏：`LauncherPage.LoadGames` 里按 `CurrentGameBiz` 找下标，独立窗口打开即定位到该游戏。
- **验收表建立**：`docs/linux-port/acceptance-table.md` —— 27 行（4 基类 + 23 功能），每行带证据与缺口，是唯一的完成度账本。首版盘点：✅15 / 🟡5 / ⛔6 / 🚫1；顺手纠正一处：`GachaPage` 只是空壳占位页（原审计写的"已有导入"不成立），Gacha 记为 ⛔。
- **功能 18 SelfQuery 落地**：`src/Starward.Linux/SelfQuery/SelfQueryService.cs` —— HTTP 半沿用上游 `SelfQueryClient`（`InitializeAsync(url, gameBiz)` 自己签名/重试/解析），本层只管本地半：分页取到不满一页为止、`INSERT OR REPLACE` 幂等入库、`all=true` 按 `yyyy-MM%` 删同月再写（服务器纠正过的记录才能替换旧值）。三游戏各自的 `Get*Uids` / `Get*QueryItemsNumSum` / `Update*QueryItemsAsync`；ZZZ 的 `PurchaseGift` 无金额，报记录条数。
  - 页面：`src/Starward.LinuxApp/Pages/SelfQueryPage.xaml(.cs)`，**不经过 WebView**——上游把入口藏在设备指纹登录后面，而这个接口只认页面给你的 url，所以直接给输入框。启动器页新增「自助查询」按钮，按当前游戏的 `GameBiz` 导航。`STARWARD_PROBE=selfquery` 可直达（截图 `selfquery-page.png`）。
  - 单测 225 → **231 绿**（幂等、同月替换、加/减分离、ZZZ 礼包计数、三游戏互不串号）。新增用例必须挂 `[Collection("database")]`，否则与其它库用例并行改同一个 `StarwardDatabase.SetDatabase` 静态路径。
- **修 `dotnet app.dll` 启动时自重启丢参数**：`WebViewEnvironment.TryRestart` 原先一律 `ProcessPath + 参数`，用 `dotnet Starward.LinuxApp.dll` 启动时 `ProcessPath` 是 muxer，重启会变成 `dotnet` 裸调用（打印 usage 后退出）。现在识别 muxer，把程序集路径作为第一个参数带上；apphost 启动路径不变。
- **背景合成完成**：`src/Starward.Linux/Imaging/ImageEffects.cs`（`Blur` 降采样后模糊再放大、`CoverFill` 裁切填满、`Tint` 叠加、`TryDecodeFile`），预览 `docs/linux-port/background-blur.png`（1280×720 cover → σ45 降采样 6 → 35% 压暗 + 暗角）。
- **F28（GameSetting HDR 的新缺口）**：`GenshinHDRLuminanceSettingDialog` 依赖 `Assets/Image/Scene.jxr`、`UI.jxr`（JPEG XR，TIFF 封装 `II BC 01`）。实测 **Skia 解不出来**（`TryDecodeFile` 返回 null，`STARWARD_JXR=…` 门控测试为证）。处置：用官方仓库里的 `extra/jxrlib 1.4.7-1`（`JxrDecApp`）在构建期一次性转成 PNG 随包分发，运行期不需要解码器；该包本机未安装，装不装等指令。
- Windows 的 `CanvasDevice.DeviceLost` 在 Linux 无对应机制（进程内 Skia 无 GPU 设备丢失概念），背景视频路径不需要设备恢复逻辑。
- 单测 99 → **107 绿**。

- **Widget 卡片渲染完成（共享骨架）**：`WidgetCardRenderer.Render(WidgetCardSpec)` 输出 600×608（300×304 设计稿 2x），含封面裁切 + 纵向压暗、账号 chip（头像圆裁/首字占位、昵称省略号）、更新时间右对齐、体力区（数字 + `/上限` + 回复倒计时）、下方行面板；布局按游戏区分（zzz：X=12/W=576/pad 18 + 底部渐隐与近黑底板；其余 X=14/W=572/pad 24）。预览 `docs/linux-port/widget-skia.png`、`widget-skia-zzz.png`。
  - **仍缺**：zzz 的 survey/active 特色块与 `zzz-letter` 水印、各游戏真实图标资源（现用圆点/菱形占位）。
- 单测 88 → **99 绿**（尺寸、面板压暗、字形像素、金色数值、封面 cover 裁切、缺图回退、三种布局、长昵称省略）。

- **截图链路打通**：`ScreenshotPortal`（`org.freedesktop.portal.Screenshot`，请求路径按规范由 unique name + handle_token 预计算，`Response` 信号读 `(u, a{sv})` → `uri`）、`ScreenshotService`（把 portal 落盘的文件移入 Starward 截图目录、生成 320 缩略图，非 0 响应码视为用户取消）。真机实测（2026-12-07）：非交互截图 **246–294 ms** 返回，`~/图片/Screenshot_20261207_*.png`，295,964 字节，随后归档并出缩略图。
- **F27**：XDG portal 在本机 KDE 上**不弹授权框**、非交互截图直接成功；portal 写入的是用户配置的本地化目录（中文系统为 `~/图片`），所以要靠返回的 `uri` 而不是猜路径。
- 单测 84 → **88 绿**（请求路径、`file://` 转路径、选项字典、服务归档与取消、时间戳命名）。

- **Skia 最小集落地**：`src/Starward.Linux/Imaging/Thumbnailer.cs`（缩放/裁剪/尺寸探测）、`ThumbnailCache.cs`（按路径+mtime+大小做键、临时文件写穿、按源失效）。10 个单测覆盖长边缩放、不放大小图、非图片字节、区域裁剪与越界、JPEG 质量、缓存复用与失效；全量 76 绿。
- **踩到一个 Skia 崩溃**：`SKCodec.Create(Stream)` / `SKBitmap.Decode(Stream)` 走托管流适配器时会读到 `Stream` 末尾之外，进程直接崩（`SKFrontBufferedManagedStream.OnPeek`）。改成读全量字节 → `SKData.CreateCopy` → `SKCodec/SKBitmap`，并把原因写进代码注释。

- **WebView 闸门通过**：`STARWARD_PROBE=webview` 在**不设任何环境变量**的干净环境下渲染正常（`m0-webview-gate-pass.png`），DMABUF 开关在进程内由 `libc setenv` 生效（F26 更正）。
- **运行时层端到端通过**（F23）：`ProtonLauncher` 三件套真机拉起原神，`/proc` 归属判定工作正常。定位过程同时确认两个容易踩的坑：`waitforexitandrun` 常驻（F24）、首个进程是 `wineboot` 而非游戏（F25）。
- 给 `ProcessWatcher` 补 `WaitForAsync`（谓词等待）与 `WaitForQuietAsync`（有界静默等待），端到端用例不再依赖"游戏自己退出"才结束。
- 修 `WINEPREFIX` 尾斜杠导致的归属漏判（`Normalize` 统一 `TrimEnd('/')`）。

**2026-12-06**
- **A1 验证通过**：dwproton 直调即由 `steam.exe` 拉起，反作弊放行，游戏进到协议/登录层（F17）。证据 `m1-genshin-agreement.png`。
- 新增 F18（B 服 CEF 弹窗不接受注入输入）、F19（prefix 333 MB 含 FSR4 组件）。
- A3 经用户裁定取消验证。
- 实测 dwproton 8 项（F1–F3、F5–F11），推翻"dwproton 内置 MangoHud"的旧结论。
- 建项目级 `AGENTS.md`（从全局文件迁出技术决策）。
- 产出功能面审计 `feature-audit.md`、界面规格 `ui-spec.md`、本交接文档 `state.md`。
- 对齐 `plan`：prefix 路径去区服维度、存储路径与代码一致、删除无出处的错误串、反作弊结论加证据分级、新增 §4.6 切服与 §5.5 WebView 主线。
- 撤回两处错误判断：切服需改三键（实为一键）、B→官需清理 SDK（实为无需）。
- 教训：`02134bc` 是在用户只说"先看看"时擅自提交的，已确认不应发生——提交必须由用户明确要求。

## 2026-12-07 · 战绩分栏（功能 10）

- 新增 `src/Starward.Linux/GameRecord/RecordReport.cs`：`RecordRow(Label,Value)`、`RecordBoard(Title,Period,Rows)` + `ForSpiralAbyss`/`ForForgottenHall`/`ForShiyuDefense`/`Empty`。纯函数，不需要 Cookie 就能测。
- `GameRecordService` 增 `GetSpiralAbyssAsync`/`GetForgottenHallAsync`/`GetShiyuDefenseAsync`，异常统一包成 `GameRecordException`。
- `GameRecordPage` 增「本期战绩」分栏（`BoardSection`/`BoardList`/`BoardStatus`），按游戏取对应接口；`STARWARD_PROBE_BOARDS=1` 渲染示例数据（带「不是真实战绩」说明）供无账号截图。
- 8 例夹具测试 `RecordReportTests`；截图 `docs/linux-port/game-record-boards.png`。
- 平台差异（F31）：Windows 用 Win2D 画曲线图，Linux 只把同一批数字摊成「标签/数值」行——读的是"打到几层、多少星、几次战斗"，列表能答，图表不能额外给出信息。
- 未验：真实 Cookie 下的三张面板（无账号）。深境螺旋排名只有角色 id，没有名字表，故只打数值。

## 2026-12-07 · 安装链路的两个内核原语（功能 7 前置）

- 新增 `src/Starward.Linux/Games/FileOps.cs`：`FreeBytes(path)`（不存在则向上找最近存在的祖先再读 `DriveInfo`）、`HasRoomFor(path, required, headroom)`、`TryLinkOrCopyAsync(source, destination)`（`link(2)` P/Invoke，失败退化为复制，返回是否真链接）。
- `GameInstallPlanner.FreeSpace` 改为委托 `FileOps.FreeBytes`，删掉重复实现；空路径仍返回 0。
- 6 例测试 `FileOpsTests`（链接共享 inode：删源后目标仍可读、目标已存在时被替换、源缺失先抛、未来目录按卷测量、剩余空间比较）。
- **F34（功能 7 的现状，已核到代码级）**：`Starward.GameInstall` 在本机 `net11.0` **能编译**（0 错误）。三处 `Kernel32.CreateHardLink` —— `Service/HardLinkService.cs:68`、`GameInstallRunner.cs:430`、`HotUpdate/GenshinHotUpdateStep.cs:173` —— **全部被文件系统类型判断挡住**（前两处 `DriveFormat is "NTFS" or "ReFS"` 才走链接，第三处在根目录相同且 NTFS/ReFS 时才尝试），本机 `/home` 是 **btrfs**，因此 `canHardLink` 恒为 false、直接走 `File.Copy`，**不会抛 `DllNotFoundException`**。
- **F35（由此产生的代价）**：非 NTFS/ReFS 上安装/打补丁不做硬链接复用——已有相同 MD5 的文件要整份复制（多占磁盘、多花 I/O），`GameFileDatabase` 也不会积累条目（`TryHardLinkAsync` 提前 return false）。这是性能与空间问题，不是功能阻塞。
- 未做：真实安装（原神 ~100GB / 崩坏3 ~20GB），受磁盘与带宽限制未启动；`DownloadService` 是 `internal` 且依赖 `IHttpClientFactory` + `ILogger`，要复用需先给出 `IServiceProvider` 装配。

## 2026-12-07 · 登录自启（功能 19 的一项）

- 新增 `src/Starward.Linux/Interop/AutostartRegistration.cs`：按 freedesktop 契约写 `$XDG_CONFIG_HOME/autostart/com.starward.linux.desktop`（`Exec=<exe> --minimized`、`X-GNOME-Autostart-enabled=true`），`Enable`/`Disable`/`IsEnabled`/`PointsAt`，权限 0600；不 spawn 任何进程。
- 设置页「启动与记录」加「登录时自动启动（隐藏窗口）」勾选 + 说明行；以 `dotnet` 宿主启动时拒绝写入并说明原因（那时 `Environment.ProcessPath` 是 muxer，写进去的自启项起不来）。
- 探针 `STARWARD_PROBE=settings` + `STARWARD_PROBE_AUTOSTART=1|0` 写完即用 shell 读文件核对。
- 真机（隔离 `XDG_CONFIG_HOME`）：文件内容 `Exec=/home/.../net11.0-desktop/Starward.LinuxApp --minimized`，权限 `-rw-------`。
- 5 例测试 `AutostartRegistrationTests`。

- **2026-12-07 DMABUF 开关改为进程内生效**：删除自重启整套机制（`ReexecMarker`/`ShouldReexec`/`TryRestart` 及其 argv 修补），`WebViewEnvironment.NativeWriter` 走 `libc setenv`；`WebViewEnvironmentTests` 10 例（含 C 环境读回断言）；真机干净环境 0 条 GBM 报错、WebView 页面正常渲染（`dmabuf-inprocess.png`），全量 399 绿。

- **2026-12-07 单实例转发回到上游写法**：Uno 的 `AppInstance` 现在真的跨进程（Unix 域套接字，`<XDG_RUNTIME_DIR>/uno-appinstance/<key>.sock`）；应用侧删除自建 `SingleInstanceService`（183 行）与其测试，改回 `FindOrRegisterForKey("Starward.Linux")` + `RedirectActivationToAsync` 后退出。真机：B 转发后退出、A 记 `activation received: Launch`。坑：属主必须是 `AppInstance.GetCurrent()` 那个对象，否则 `NotifyLaunched()` 标在别处、转发来的激活不会触发 `Activated`；`AppInstance` 在 `Uno.WinRT.dll`，本地构建要用 `Uno.WinRT.Generic.csproj`（Reference flavor 缺 `DispatchOverride`，运行期 `MissingMethodException`）。全量 396 绿。

- **2026-12-07 两个页面回到真实源**：P3（`WebResourceRequested`）落地后，`HypLoginPage` 改成上游同形——导航 `https://hyp-api.mihoyo.com/index.html?...`，拦截里只把 `Assets/Web/hyp_cn` 下的 index/css/js 就地返回（`index.html` 923 B、`vendors…js` 3.5 MB 均来自磁盘），图片与 API 交给网络；`NoticesPage` 直接导航 `sdk.mihoyo.com` 的 SDK 页即可（公告列表与配图完整渲染）。随之删除 `LocalContentHost` 的反代与 origin 重写（`StartProxy`/`ProxyAsync`/`IsTextual`），只留「纯静态目录 + 回环」一职；全量 393 绿。截图 `hyp-login.png`、`notices-page.png`。
