# M0 桌面能力验证记录（2026-12-03）

> **历史快照（截至 2026-12-07，原文日期 2026-12-03）· 已过时，不作为实施/验收依据；现行文档见 [../README.md](../README.md)。**
>
> 本文保留当时实验记录及后续补注，未按现行结论改写；“已通过/部分通过/待 M1”等为当时判断，结论以现行文档为准。

## 单实例（已通过）

- 实现：`src/Starward.Linux/Interop/SingleInstanceService.cs`，`XDG_RUNTIME_DIR` 下 Unix socket。
- 首个实例监听；后续实例转发命令行 JSON 后退出；无外部进程。
- 测试：`tests/Starward.Tests/Interop/SingleInstanceServiceTests.cs`（转发 / 释放 / 陈旧文件替换）。
- 实测（Xvfb :99，两个进程）：

```text
second exit=0
[starward] another instance is running; forwarded command line.
[starward] second instance:
```

## WebView2 / GTK（部分通过，尺寸不可靠）

- 开启 `UnoFeatures=WebView`，页面使用 `<WebView2 Source="file:///tmp/wvprobe/index.html" />`。
- 运行后窗口列表出现 `Uno WebView <id>`，内容确实渲染（WebKitGTK 工作）。
- 但嵌入尺寸不跟随布局：WebView 的 X11 子窗口保持约 **200×150**，布局区域 640×240 只显示左上角一块（见 `m0-webview.png`）。
- 结论（2026-12-03 时点）：WebView 可用于**固定尺寸的独立窗口**（登录/公告），不能依赖它填充布局；`WebResourceRequested` 在 Uno Linux 仍未实现，登录必须走 API 直连或外部浏览器。

> **2026-12-07 复测（作废上述尺寸结论）**：Uno 7.0.65 + XWayland 下子窗口逐帧跟随布局（449×425、改窗口后 931×685，F20），**不需要 fork**。当天还在干净环境下跑通完整闸门：启动自动重启带 `WEBKIT_DISABLE_DMABUF_RENDERER=1`（F26），`STARWARD_PROBE=webview` 正常渲染，见 `m0-webview-gate-pass.png`。`WebResourceRequested` 缺口仍成立，替代方案是本地回环 HTTP 服务。

> **2026-12-06 更新**：功能面审计发现 WebView 在 7 个功能里共 **183 处**引用（`feature-audit.md` §0），因此"固定尺寸可用"这个结论不能接受。该缺陷升级为**全案第一主线**：fork Uno 的 WebKitGTK host 修正子窗口尺寸，见 `plan-dwproton-first.md` 5.5。本文件保留为缺陷的原始记录。

## MediaPlayerElement / libvlc（已通过）

- 开启 `UnoFeatures=MediaPlayerElement`，`<MediaPlayerElement Source="file:///tmp/wvprobe/test.mp4" AutoPlay="True" />`。
- Xvfb 下 10 秒后截图：视频画面**正确填充布局区域**（见 `m0-media.png`），与 Avalonia + LibVLC 的“独立小窗”不同。
- libvlc 会先尝试 VAAPI 并打印 `vaInitialize`/`video output creation failed`，但随即回退软件渲染成功；真实会话有 GPU 时应走硬件解码。
- 结论：背景视频可以用 MediaPlayerElement，无需 Win2D/VideoFrame 路径。

## SNI 托盘（已通过注册与 Activate，菜单待 M1）

- 实现：`src/Starward.Linux/Tray/StatusNotifierItemHost.cs`（低层 `Tmds.DBus.Protocol`，手写 Introspect / Properties.Get/GetAll/Set 与 Activate 等方法）+ `TrayService.cs`（注册 `org.kde.StatusNotifierItem-<pid>-1` 到 `org.kde.StatusNotifierWatcher`）。
- 高层 `Tmds.DBus 0.21.2`（codegen 包）无法导出 `org.freedesktop.DBus.Properties`（GetAll 报 UnknownMethod）；改用 `Tmds.DBus.Protocol 0.95.2` —— 这是同项目的当前 API，低层实现 `IPathMethodHandler` 是其正常用法，**不是垫片**（2026-12-07 更正）。
- 真实 Plasma 会话实测：
  - `RegisteredStatusNotifierItems` 出现 `org.kde.StatusNotifierItem-596597-1/StatusNotifierItem`；
  - `dbus-send … org.kde.StatusNotifierItem.Activate` 返回成功，窗口保持激活。
- 未做：DBusMenu（右键菜单）、IconPixmap（当前只给 IconName，需随包安装图标）、SecondaryActivate 行为。
- 测试：`tests/Starward.Tests/Tray/StatusNotifierItemHostTests.cs`（属性字典、服务名、Introspect XML、路径）。
