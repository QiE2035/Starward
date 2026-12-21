# M0 Win2D / 媒体 / VLC 实测记录

> **历史快照（截至 2026-12-06，原文日期 2026-12-03）· 已过时，不作为实施/验收依据；现行文档见 [../README.md](../README.md)。**
>
> 本文保留当时探针记录与补注，未按现行结论改写；文中的覆盖范围判断与项目路径仅代表当时状态。

日期：2026-12-03
环境：CachyOS，NVIDIA RTX 3050 Laptop（620.73.04），Xvfb + 真实 X11/XWayland 会话

## Win2D（`Uno.WinUI.Graphics2DSK`）

探针项目：`/tmp/pw2d/app`（未纳入仓库），`Uno.Sdk 7.0.22` + `Uno.WinUI.Graphics2DSK 7.0.65`，`net11.0-desktop`。

覆盖的能力（编译 + 运行均通过，输出 `W2D_SMOKE_DONE`）：

- `CanvasDevice.GetSharedDevice()`
- `CanvasRenderTarget` + `CreateDrawingSession()`
- `CanvasBitmap.CreateFromColors`
- 线性渐变画刷（`CanvasLinearGradientBrush`）
- 位图绘制（旋转矩形/圆形裁切）
- `CanvasCommandList` + `DrawingSession.DrawImage`
- `CanvasPathBuilder` + `CanvasGeometry`
- 多 View 共享同一设备
- 像素回读 `GetPixel`，颜色符合预期

结论：Win2D 的位图/D2D 绘图子集在 Skia 上可用；**滤镜与效果**（`CanvasEffect`、`BlendEffect`、`GaussianBlurEffect`、`Matrix5x4`、`CanvasSpriteBatch`、`CanvasVirtualBitmap`、`CanvasSwapChain`、`CanvasImageBrush`、effect graph 形式的 `CreateDrawingSession` 用法）不在本包覆盖范围，需要单独替换（Starward 的 Codec/背景模糊属于此列）。

> 措辞澄清（2026-12-06）：覆盖清单里的 `CanvasRenderTarget` + `CreateDrawingSession()` 指**普通绘制会话**可用；"不在覆盖"的是把 `CanvasRenderTarget` 当作 **effect graph 节点**的用法。两者不矛盾，原表述容易误读。

## 媒体

- Avalonia + `LibVLCSharp.Avalonia 3.10.2`：可播放 mp4，但视频渲染为独立 X11 子窗口，不参与合成（Avalonia 侧已知限制）。
- Uno `MediaPlayerElement`：官方声明 Linux 经 libvlc，内嵌播放；Starward 全仓库仅 `GameReservationView.xaml` 4 处使用，迁移成本低。

## 附：Starward 的 Win2D 使用面

`src/Starward.Win2D/` 与 `Features/Codec/`、`Features/Background/AppBackground.xaml.cs`、`Features/Widget/` 使用 `Microsoft.Graphics.Canvas`/ComputeSharp D2D1；这些是 M5/M6 的替换目标（SkiaSharp 或 Graphics2DSK 子集），不阻塞 M1 外壳。
