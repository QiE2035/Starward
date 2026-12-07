# 当前状态

> **唯一职责**：回答“现在是什么状态、什么能用、卡在哪、下一步做什么”。
> **不负责**：需求口径（见 `requirements.md`）、覆盖率（见 `porting-ledger.md`）、功能可用性（见 `acceptance-table.md`）、历史（见 `archive/`）。
> 更新时机：每次实质推进、每次阻塞或解阻之后。只写“现在”，历史进 `archive/changelog.md`。

最后更新：2026-12-07。

---

## 1. 分支与构建

| 项 | 值 |
|---|---|
| 分支 | `feat/linux-uno` |
| 解决方案 | `Starward.slnx` |
| Uno | `Uno.Sdk 7.0.22`（`global.json`）/ 运行时包 `Uno.WinUI 7.0.65` |
| 外壳 TFM | `net11.0-desktop`，`UnoFeatures=Skia;Toolkit;WebView;MediaPlayerElement` |
| 应用层状态 | 上游 `src/Starward/**` **0 文件纳入编译**；`Starward.LinuxApp` 现有 8 个手写页面是临时验证壳（见台账例外表） |

## 2. 已经能跑的东西

| 能力 | 证据 |
|---|---|
| dwproton 真实拉起原神并通过反作弊 | 进程链 `proton → steam.exe → YuanShen.exe → BLPlatform64/game_security_protection.exe`，无 1114/643；`screenshots/m1-genshin-agreement.png` |
| 运行时端到端单测（`STARWARD_E2E=1`） | `ProtonLaunchIntegrationTests`，首建 prefix 328 MB，冷启动 4–8 s |
| 安装栈（上游 `Starward.GameInstall` 原样引用） | 真机跑通下载阶段：`2974 chunk files, network 146,431,312,377 bytes`，35 s 落盘 331 MB |
| 托盘（StatusNotifierItem + DBusMenu 右键菜单） | `busctl --user` 可见 `org.kde.StatusNotifierItem-<pid>-1`，菜单 8 行，Event 能唤出窗口/退出 |
| WebView 渲染（Skia + X11 provider） | 页面 + 中文字体 + JS 正常；NVIDIA 上需关 DMABUF 渲染器（已自动处理） |
| WebView 消息面（`chrome.webview` 桥） | 页面注入 `window.chrome.webview`，双向 JSON 通 |
| 注册表读写（`user.reg`） | 读入再序列化**字节级一致**；写后用 `wine reg query` 回验一致 |
| 手柄按键映射 | `Silk.NET.SDL` 枚举到真实 device；evdev 事件解码有真机用例 |

## 3. 卡住的地方

| # | 阻塞 | 影响 | 现状 |
|---|---|---|---|
| B1 | **WebKitGTK 无法在“不改 URL”的前提下替换响应** | 米哈游登录页只能本地供给，origin 变成回环 → 跨源调 API 失败（`Network Error`）；公告页这类整站反代不受影响 | 已定性为平台能力缺口；上游 issue 草稿在 [`issues/webkitgtk-resource-replacement.md`](issues/webkitgtk-resource-replacement.md)，待提交。登录类功能全部冻结 |
| B2 | 登录/战绩/抽卡刷新需要真账号 | 8 类功能只能验到“请求链路通、错误映射对” | 冻结，等用户提供账号或明确替代路径 |
| B3 | Skia 重写未开始 | 上游 5 个功能、约 200 处 Win2D/Canvas 调用 | 排在运行时之后 |
| B4 | 上游应用层未纳入编译 | 所有功能目前由手写页面支撑，按路线 A 口径**都不算移植完成** | 本轮纠偏后的第一条主线 |
| B5 | `hyg_cn`（官服星布谷地）从未在 dwproton 下拉起过 | 四款验收底线之一，未验证即无法结案 | 本机有 `~/Games/hyg_cn` 1.0.0（官方形状 `config.ini`），上游 `GameId.hyg_cn = ERYDdvf0w8`、数据库表映射齐全，只差真机跑一次 |

## 3.1 2026-12-08 实测：全量纳入编译的缺口

`UpstreamSpike.props` 把上游 274 个 `.cs` + 88 个 `.xaml` 链进 Uno head 编译，当前 **88 行 / 30 个去重错误**（起点 846/423；补 Win2D 兼容层后 636/326；按上游版本接回可移植包后 150/71；接上 Linux 版 Codec 后 99；补 swap chain 与托盘控件、并给 Uno 打 `{x:Null}` 与 `x:Bind` 空参数补丁后 88/30）。剩余主要是 `Starward.GameInput`、Windows 小组件、像素着色器族与少量包引用，唯一剩余 XAML 缺陷在 `ShiyuDefensePage.xaml`。明细与分类见 `porting-ledger.md` §2.2。最大两块是 Win2D（约 220 行）与上游 XAML 用的 CommunityToolkit/Interactivity 控件（约 110 行）。

由此调整 M2 顺序：**先补 SkiaSharp 绘制层与 `Starward.Codec`，再全量纳入编译**。原计划的「单功能打样」在实测里不成立——`AppConfig.ServiceProvider.cs` 是组合根，注册全部 23 个功能，单独接一个页面会连带 39 个「命名空间不存在」错误。

## 3.2 2026-12-08：`Starward.Codec` 是 Next 大件（60 行错误）

`Starward.Codec` 是 NuGet 包 `0.5.2`，**只有 `net10.0-windows7.0` 一个 TFM**，内容是 libavif / libjxl / libultrahdr / lcms2 / libvpx 的 P/Invoke 包装。上游 6 个 `Features/Codec/*.cs` 全靠它，缺它就有 60 行「命名空间 `Starward.Codec` 不存在」。

本机已装 `libavif 1.4.2`、`libjxl 0.13`、`lcms2 2.20`，**没有 `libultrahdr`**。因此可行路线是：取上游 `large-resource` 分支的 Codec 源码（nuspec 里写了 `github.com/Scighost/Starward/tree/large-resource`），用同一套源码对 Linux 的 `.so` 编译；UltraHDR 缺库部分做能力探测降级。这需要一次源码获取，属待办而不是已决。

## 4. 下一步（按顺序）

1. **上游应用层进 Uno head**：先挑一个单页面、无 Win2D、依赖少的功能（建议 `GameSetting`），把它连同 `PageBase` 一起纳入编译并真机跑通，测出 Uno 吃上游 XAML 的真实坑位。
2. 按坑位结论决定规模化接入方式（逐目录推进 / 需要先补的 Uno 补丁清单）。
3. 每纳入一个上游文件，同步更新 `porting-ledger.md`；手写页面逐个退役。
4. 登录类维持冻结；非登录部分继续（Codec、抽卡、安装、设置、托盘、手柄均已可用）。

## 5. 现行实测事实索引

编号沿用历史 F 编号，避免文档互相引用时错位；**只列对当前决策还有约束力的条目**。

| # | 事实 |
|---|---|
| F20 | Uno 7.0.65 的 X11 WebView 子窗口尺寸已随布局同步（旧“固定 200×150”结论来自 7.0.22 + Xvfb） |
| F21 | NVIDIA 上 WebView 白屏真因是 WebKit 的 DMABUF 渲染器；`WEBKIT_DISABLE_DMABUF_RENDERER=1` 后正常 |
| F26 | 托管 `Environment.SetEnvironmentVariable` 对该变量无效，**必须 libc `setenv` 且在 WebKit 初始化前**；已不需要自重启 |
| F22 | `WebResourceRequested` 在 Uno X11 里已实现（P1）：请求改写为回环 `http://<host>.localhost:<port>/`，`nativeImplementation` 管理本地文件供给 |
| F17/F23–F25 | dwproton 拉起原神过反作弊；`proton run` 异步且退出码恒 0，只能按 `/proc` 观测；`WINEPREFIX` 带尾斜杠需 `TrimEnd('/')`；首个进程是 `wineboot.exe` |
| F13/F14 | 真实 `config.ini` 有 `uapc={...}`、`downloading_mode=`（空值）等键；`SetGameConfigIniAsync` 会丢空值键并重排 → 切服只做定点替换 |
| F34/F35 | 上游三处 `Kernel32.CreateHardLink` 被 NTFS/ReFS 判断挡住，btrfs 上不崩、退化为整份复制（失去硬链接复用） |
| F5/F6 | `user.reg` 98 节 / 148,955 字节，读入再序列化字节级一致 |
| F36 | 画面设置：原神三个 DWORD 键、星铁/绝区零共用宽高键 + 全屏键语义不同（1 全屏 / 3 窗口），星铁帧率要同时把画质预设置 0 |
| F30 | 抽卡链接可从 `<install>/<Game>_Data/webCaches/*/Cache/Cache_Data/data_2` 读出，不依赖 WebView |
| F27/F28 | Tmds `MessageWriter` 是带偏移的 ref struct，传参即丢正文；`av` 节点必须先写 variant 签名 |
