# 移植台账（以上游文件为单位的覆盖率）

> **唯一职责**：回答“上游的哪个文件已经纳入编译、能跑、验收过”，以及“哪些地方用了临时实现、为什么、什么时候能回退”。
> **不负责**：功能好不好用（见 `acceptance-table.md`）、需求口径（见 `requirements.md`）、补丁细节（见 `patches.md`）。
> 更新时机：每纳入一个上游文件、每新增/撤销一条临时实现。

> **路径说明（2026-12-13，P3）**：head `src/Starward.LinuxApp/` 已删除，本表中以它开头的路径都是**当时的取证记录**；对应代码现在位于 `src/Starward.Linux/`（平台实现、Drawing、Interop、Tray、Storage、Widget）或直接在上游文件里。探针与 `STARWARD_PROBE*` 环境变量同样随 head 删除，替代形态是 `tests/Starward.Tests` 里的 `Category=LinuxSmoke` 用例（待补）。

状态只有四档：`未纳入编译` → `已纳入编译` → `能运行` → `已验收`。**只有本表能写“移植完成”。**

建立于 2026-12-07：当时上游应用层 **0 个文件**纳入编译（只有 `Starward.Core` / `GameInstall` / `Compat` / `Assets` 被原样引用）。
口径依据：`requirements.md` 的 R3 组（路线 A）与 R5 组（验收三档）。

## 1. 基类（4）

| 上游文件 | 状态 | 说明 |
|---|---|---|
| `src/Starward/Features/PageBase.cs` | 已纳入编译 | |
| `src/Starward/Features/WindowBase.cs` | 已纳入编译 | |
| `src/Starward/Features/ContentDialogBase.cs` | 已纳入编译 | |
| `src/Starward/Features/GameFeatureConfig.cs` | 已纳入编译 | |

## 2. 功能目录（23）

| 功能目录 | .cs | .xaml | 行数 | 纳入编译 | 例外 |
|---|---|---|---|---|---|
| Background | 9 | 5 | 3063 | 能运行 | 壁纸解码改 `BitmapImage.SetSourceAsync` + Skia 取色（§2.8，2026-12-13）；视频背景待 P5 |
| CloudGame | 2 | 1 | 313 | 已纳入编译 | — |
| Codec | 8 | 0 | 2207 | 已纳入编译 | 依赖改引原版 dll + 系统库（§2.5，2026-12-13）；JXL/AVIF 真图解码已验证，UltraHDR 缺库时降级不崩 |
| Database | 3 | 0 | 1454 | 已纳入编译 | — |
| Gacha | 32 | 8 | 8866 | 已纳入编译 | 页面已渲染（§2.10） |
| GameAccount | 4 | 1 | 625 | 已纳入编译 | — |
| GameInstall | 8 | 4 | 2472 | 已纳入编译 | 真机验收（2026-12-08）：`InstallGameDialog` 走真实 HoYoPlay API——版本 7.2.0、游戏资源 122.84 GB、语音 13.54 GB、所需空间 140.04 GB、可用空间 433.00 GB，默认路径 `/home/qie2035/Games/HoYoGame/miHoYo/Genshin Impact Game`；真实下载/更新/修复未跑 |
| GameLauncher | 15 | 8 | 5793 | 已纳入编译 | — |
| GamepadControl | 2 | 1 | 1430 | 已纳入编译 | — |
| GameRecord | 31 | 16 | 15675 | 已纳入编译 | 页面已渲染（§2.10） |
| GameSelector | 15 | 7 | 4770 | 已纳入编译 | — |
| GameSetting | 5 | 2 | 1650 | 能运行 | 页面：`STARWARD_PROBE=upstream-page` 真机渲染并回填设置（`screenshots/upstream-game-setting.png`）；读写：页面自己的 `ApplySettingCommand` 把 `1600x900`+窗口化写进 `<data>/prefixes/hk4e_cn/pfx/user.reg`，探针回读一致。两个把关的 Skia 侧桩（`DisplayArea`、`Microsoft.Graphics.Display`）见 §2.7 |
| Overlay | 3 | 1 | 359 | 已纳入编译 | — |
| Passport | 5 | 1 | 1600 | 已纳入编译 | 登录冻结（`R8.1`/`R8.5`），平台层 `Passport/` 已删 |
| PlayTime | 12 | 2 | 2484 | 已纳入编译 | — |
| RPC | 3 | 0 | 305 | 已纳入编译 | — |
| Screenshot | 16 | 7 | 8439 | 已纳入编译 | 页面已渲染（§2.10） |
| SelfQuery | 3 | 1 | 1492 | 已纳入编译 | 页面已渲染（§2.10） |
| Setting | 14 | 11 | 4019 | 已纳入编译 | 页面已渲染（§2.10） |
| Update | 8 | 1 | 2376 | 已纳入编译 | Windows 自更新路径缝掉，只留「AUR 版本对比 + 提示」（`R4.10`）；`Starward.HPatch` 与自更新无关，见 §2.5 与 `status.md` F58 |
| UrlProtocol | 2 | 1 | 213 | 已纳入编译 | — |
| ViewHost | 12 | 6 | 2172 | 能运行 | 上游 `MainWindow`（+`MainView`、`GameSwitcher`、`ContentDialog` 宿主）在真机渲染整套外壳：横幅轮播、游戏切换栏、miHoYo/HoYoverse 切换、搜索与「…」、教学提示条，截图 `screenshots/upstream-shell.png`；spike 构建里已是**默认入口**。平台缝见 §2.8 |
| Widget | 20 | 1 | 5381 | 已纳入编译 | — |

## 2.1 每个目录的 Windows 依赖与 Linux 方案

下表由 2026-12-07 的功能面审计整理而来，数字为当时统计；口径依据 `requirements.md` R11。

| 依赖 | 规模 | 分布 | Linux 方案 |
|---|---|---|---|
| `WebView2` | 183 处 | Gacha 25、GameRecord 52、Passport 30、Update 26、GameLauncher 21、GameInstall 17、ViewHost 12 | 保留 WebView（Uno X11 provider + P1–P10、P29）；provider 渲染已实测，子资源拦截缺口见 §2.12；登录类冻结 |
| Win2D / Canvas | ~200 处（`Microsoft.Graphics.Canvas` 引用 41 处 / 25 文件） | Codec、Widget、Screenshot、Background、GameSetting | **先用 Uno 自带的 Win2D 子集**（`src/Uno.UI.Composition/Win2D/**`，`ColorMatrixEffect` 等在 Skia 上有真实实现），只补缺的成员；确实缺的再 SkiaSharp（2026-12-09 更正，见 §2.3/§2.4） |
| `Vanara.PInvoke` | 分散 | Overlay 3、Screenshot 7、Setting 4、Codec 1、GameSelector 1、UrlProtocol 1 | 逐点换 libc / XDG / portal，不留 P/Invoke 壳 |
| `DispatcherQueue` | ~30 处 | 多个页面 | Uno 有同名 API，改名即可 |
| `Microsoft.UI.Windowing` | 22 文件 | 多窗口、标题栏 | Uno `AppWindow` 等价物 |
| `Windows.Storage` | 22 文件 | 路径、文件句柄 | `LinuxPathService` + `System.IO` |
| `Microsoft.Win32.Registry` | 11 文件、约 60 处调用 | 游戏与应用的键值读写 | `src/Starward.Linux/Registry/LinuxRegistry*.cs`（游戏键 → prefix 的 `user.reg`，其余 HKCU 键 → 应用 `user.reg`；上游调用点不改，靠全局 `using` 别名把 `Registry` 绑到 Linux 实现） |

逐目录要点（完整表在归档文件里）：

| 功能 | Linux 关键动作 |
|---|---|
| Background | SkiaSharp `RuntimeEffect` 做模糊/着色 |
| CloudGame | 只开官方网页版 |
| Codec | **引用原版 `Starward.Codec` dll**（纯托管壳）+ 系统原生库 + `DllImportResolver`，VP9 换 ffmpeg（§2.5，2026-12-09 更正；不再重写、不再反编译） |
| Database | 换 `LinuxPathService`（已完成） |
| Gacha | WebView 相关冻结；本地记录/统计/图已可用 |
| GameAccount | 已由 `WineAccountRegistry` 覆盖 |
| GameInstall | 复用上游 Sophon 安装栈 |
| GameLauncher | WebView 公告、进程观测、切服定点替换 |
| GamepadControl | `Silk.NET.SDL` + evdev 解码 + uinput 输出 |
| GameRecord | 报表依赖 WebView；冻结 |
| GameSelector | 注册表/目录探测换现有实现 |
| GameSetting | SkiaSharp + 读写 `user.reg` 的 DWORD/JSON |
| Overlay | **平台缺失**（游戏内网页覆盖层无等价实现） |
| Passport | 冻结（WebKitGTK 能力缺口） |
| PlayTime | `Color` 改名，其余纯逻辑 |
| RPC | Unix socket |
| Screenshot | 采集走 portal，处理走 SkiaSharp |
| SelfQuery | 纯 HTTP + 本地入库（已完成） |
| Setting | 逐项换；自启写 `~/.config/autostart/*.desktop` |
| Update | AUR RPC 版本对比 + 提示 |
| UrlProtocol | 写 `.desktop` + `mimeapps.list` |
| ViewHost | 托盘 SNI + DBusMenu；多窗口 `SecondaryWindow` |
| Widget | 全 SkiaSharp 重画卡片 |

## 2.2 全量纳入编译的实测缺口（2026-12-08）

做法：`src/Starward.LinuxApp/UpstreamSpike.props` 把 `src/Starward/**` 的 274 个 `.cs` 与 88 个 `.xaml` 以 `Compile`/`Page` 链接进 Uno head，默认关闭，用
`dotnet build src/Starward.LinuxApp/Starward.LinuxApp.csproj -p:EnableUpstreamSpike=true` 复现。

五轮之后的进展（每轮都以 `-p:EnableUpstreamSpike=true` 实测）：

| 轮次 | 做了什么 | 行错误 | 去重错误 |
|---|---|---|---|
| 1 | 原样链接上游 274 个 `.cs` + 88 个 `.xaml` | 846 | 423 |
| 2 | 补 Win2D 兼容层（§2.3） | 636 | 326 |
| 3 | 按上游版本引用 CommunityToolkit 与可移植 TFM 的 Windows 包 | 150 | 71 |
| 4 | 落地 Linux 版 `Starward.Codec`（§2.5）并接进编译 | 99 | — |
| 5 | 补 `CanvasSwapChainPanel`/`CanvasSwapChain`、`H.NotifyIcon.TaskbarIcon`，给 Uno 打三个 XAML 生成器补丁（`{x:Null}` 两种形态、`x:Bind` 空参数） | **88** | **30** |
| 6 | 接回 `Starward.GameInput`/Serilog/FusionCache 等包、引用 `Starward.Language`、补 picker 与 widget 宿主、`CanvasCommandList`/`CanvasImageSource`、Uno 公开 `Matrix5x4` | **38** | **12** |

第 3 轮的关键判断：**先怀疑依赖没接对，而不是先怀疑平台不支持**。上游 7 个 CommunityToolkit 包与 `Vanara.PInvoke.*`、`H.InputSimulator`、`ComputeSharp.D2D1`、`MiniExcel`、`System.IO.Hashing` 都带可移植 TFM（`netstandard2.0` / `net8.0` / `net9.0`），直接按上游版本引用即可，错误一次消掉 110 行。`UpstreamSpike.props` 里没有任何替换实现。

剩余 38 行错误**全部集中在三个 HDR 效果文件**：

| 文件 | 缺什么 | 下一步 |
|---|---|---|
| `Features/Codec/HDR10GammaEffect.cs` | `CanvasEffect`/`CanvasEffectGraph`、`PixelShaderEffect<T>`、`Matrix5x4` 已公开但效果基类仍缺 | 兼容层第二批：`CanvasEffect` + `CanvasEffectGraph` 走 Skia `RuntimeEffect`（SkSL 重写三个 shader） |
| `Features/Codec/SrgbGammaEffect.cs` | 同上 | 同上 |
| `Features/Codec/UhdrGainmapEffect.cs` | 同上 | 同上 |

已清零的类别（本轮）：`Starward.GameInput`（包可直接还原）、`Microsoft.Windows.Widgets`（宿主与 API 都有替身）、`Starward.Language`、`Serilog`、FusionCache 序列化、`IObjectReference`（随 ScrollViewer 例外）、`Starward.Codec.VP9Decoder`、`Microsoft.Windows.Storage`、`CanvasCommandList`/`CanvasImageSource`/`Brushes`。

结论（对应 `status.md` 的阻塞表）：

1. **打样不能只挑一个功能**：`AppConfig.ServiceProvider.cs` 是 DI 组合根，注册全部 23 个功能的服务，只接 `GameSetting` 会连带几十个“命名空间不存在”。
2. 真正的未知项只剩 **Codec 的源码获取** 与 **像素着色器换 Skia**；其余都在既定方案内。
3. M2 顺序：Codec（最大块，且 `ColorPrimaries` 依赖它）→ 着色器 → XAML 报错逐个定位 → 全量纳入后接 `GameSetting` 打样。

## 2.3 Win2D 兼容层（`src/Starward.LinuxApp/Drawing/`；其中 `Starward.Linux.Drawing` 两个类型已于 2026-12-12 迁到 `src/Starward.Linux/Drawing/`）

上游 23 个文件、约 300 处调用 Win2D。处理方式是在 `Microsoft.Graphics.Canvas` 命名空间下用 SkiaSharp 实现同名类型，**上游调用点一行不改**：

| 文件 | 覆盖的 Win2D 面 |
|---|---|
| `CanvasDevice.cs` | `GetSharedDevice()`、`MaxBitmapSizeInPixels`、DPI，以及像素格式到 `SKColorType` 的映射（Bgra8888 / Rgba8888 / Rgba16161616 / RgbaF16 / RgbaF32） |
| `CanvasBitmap.cs` | `LoadAsync`（路径与 `IRandomAccessStream`）、`CreateFromBytes`（零拷贝安装像素）、`CreateFromColors`、`SaveAsync`、`Bounds`/`Size`/`SizeInPixels`/`Format`/`Dpi`、`GetPixelBytes`/`GetPixelColors` |
| `CanvasRenderTarget.cs` | 离屏表面 + `CreateDrawingSession()`（`SKSurface` 直接画进同一块像素） |
| `CanvasDrawingSession.cs` | `Clear`、`DrawImage`（含源/目标矩形、透明度、插值）、`FillRectangle`、`DrawRectangle`、`DrawLine`、`FillGeometry`/`DrawGeometry`、`DrawTextLayout` |
| `CanvasGeometry.cs` | 矩形 / 圆角矩形 / 圆 / 包装任意 `SKPath` |
| `CanvasTextLayout.cs` | `CanvasTextFormat` 常用属性 + `CanvasTextLayout`（测量与绘制；SkiaSharp 3 的文本 API 在 `SKFont` 上，不在 `SKPaint`） |
| `CanvasEnums.cs` | `CanvasAlphaMode` / `CanvasBufferPrecision` / `CanvasImageInterpolation` / `CanvasBitmapFileFormat` / `CanvasUnits` |

两点实测：`DirectXPixelFormat` **不要在兼容层里自己定义**——Uno 自带 `Windows.Graphics.DirectX.DirectXPixelFormat`，重复定义会 `CS0104` 二义；`SKFilterQuality` 在 SkiaSharp 3 已删除，改用 `SKSamplingOptions`。

尚未覆盖（下一批）：`CanvasEffectGraph` / `CanvasEffect` / `ID2D1PixelShader` 与像素着色器（`HDR10GammaEffect` / `SrgbGammaEffect` / `UhdrGainmapEffect`，共 48 行）、`CanvasSwapChain` + `CanvasSwapChainPanel`（XAML 控件，`GenshinHDRLuminanceSettingDialog` 用）。

**2026-12-09 更正与待办**：这一层现在位于 head（`src/Starward.LinuxApp/Drawing/`），而上游 `Features/Codec/HDR10GammaEffect.cs`、`Features/Screenshot/ImageViewWindow2.xaml.cs` **直接 `using Starward.Linux.Drawing`** —— 结构倒置，删 head 即编不过（`status.md` F59）。按 `R3.1`/`R12.2` 要迁到 `src/Starward.Linux/Drawing/`，上游那两行 `using` 随命名空间改；迁移是 P1 的第 ⑤ 项。**2026-12-12 已迁完**：两个类型落在 `src/Starward.Linux/Drawing/`；`Matrix5x4Factory` 不再引 Win2D（返回 `EffectColorMatrix`），`EffectColorMatrix` 去掉依赖 Win2D 的隐式转换，`ScreenCaptureService.cs` 顶部补 `#if STARWARD_LINUX using Matrix5x4 = Starward.Linux.Drawing.EffectColorMatrix;` 接住 `new Matrix5x4(20 args)`。`grep -rn Starward.LinuxApp src/Starward` 为空。

另：Uno 7.0.65 自带 `Microsoft.Graphics.Canvas` 子集（`src/Uno.UI.Composition/Win2D/**`），所以本兼容层不是"从零造 Win2D"，而是**补 Uno 没给的那部分**；迁移时先按编译错误删掉与 Uno 重名的类型（`status.md` F60）。

## 2.4 效果管线与 `Matrix5x4` 关卡（2026-12-08）

上游 25 个 code-behind 用 Win2D 画布，另有 3 个文件用 `ComputeSharp.D2D1` 的像素着色器（`SrgbGammaEffect`、`UhdrGainmapEffect`、`HDR10GammaEffect`）。移植按「同名类型、上游不改」的原则补齐：

| 我们的实现 | 位置 | 说明 |
|---|---|---|
| `SkiaEffect` / `SkiaEffectGraph` / `PixelShaderEffect<T>` | `Drawing/ComputeSharpEffects.cs` | 图节点 + `SKRuntimeEffect` 着色器 |
| `CanvasEffect` / `CanvasEffectGraph` / `PixelShaderEffect<T>` 别名 | `Drawing/ComputeSharpNamespace.cs` | 桥接 `ComputeSharp.D2D1.WinUI` 命名空间 |
| `ColorMatrixEffect` | **暂无** | 属性类型 `Matrix5x4` 拿不到，见下 |
| `float2/3/4`、`Hlsl`、`ID2D1PixelShader` 等 | `Drawing/ComputeSharpShim.cs` | ComputeSharp 面自实现 |
| 着色器内核（sRGB、PQ、增益图） | `Drawing/ShaderKernels.cs` | 与上游 HLSL 等价 |
| 图 → 像素 | `Drawing/EffectRender.cs` | 扁平化求值 |

**全量纳入编译的当前状态（2026-12-08 02:40）**：默认构建 0 错误；`EnableUpstreamSpike=true` 时 **3 个错误**，全部是 `Matrix5x4` 的 `CS0122`（`HDR10GammaEffect.cs` 两处、`ImageViewWindow2.xaml.cs` 一处）。

**Matrix5x4 解决后的真实缺口（2026-12-08 02:51，`EnableUpstreamSpike=true`）**：

| 文件 | 错误行 | 缺什么 |
|---|---|---|
| `Features/Widget/WidgetCardPainter.cs` | 88 | `CanvasDrawingSession.TextAntialiasing`、`CanvasTextAntialiasing` 枚举、单参 `DrawImage`、`ShadowEffect` |
| `Features/Codec/ImageSaver.cs` | 58 | `Starward.Codec` 尚未提供的编码入口（存图/转码 API） |
| `Features/Widget/WidgetTextPainter.cs` | 46 | 同 `WidgetCardPainter`（文字渲染一半是 Win2D 独有 API） |
| `BindableMetadata.g.cs` | 46 | 绑定元数据里对 `CoreDispatcher`/`Color` 的引用（生成物，需查生成器对投影类型的处理） |
| `Features/Background/AppBackground.xaml.cs` | 26 | 背景绘制用到的 `CanvasSwapChainPanel` 成员 |
| `Features/Screenshot/*` | 24+24+22+22 | `IDirect3DDevice`/`CanvasDevice` 互转、屏幕抓取的 D3D 面 |
| `Features/Codec/HDR10GammaEffect.cs` | 24 | `PixelShaderEffect` 的常量缓冲/精度成员 |

合计约 630 行（含生成物重复计数）。

**2026-12-08 02:59 补完一轮后降到 454 行**。本轮新增/改动（`src/Starward.LinuxApp/Drawing/`）：

| 文件 | 内容 |
|---|---|
| `Effects.cs`（新） | `ColorMatrixEffect`、`LinearTransferEffect`、`ShadowEffect`、`WhiteLevelAdjustmentEffect`、`HdrToneMapEffect`、`HistogramEffect` 六个效果 + `HdrToneMapEffectDisplayMode`/`HistogramEffectChannelSelector` 枚举，全部公开、走 Skia 的 `SKColorFilter`/`SKImageFilter` |
| `CanvasPathBuilder.cs`（新） | `CanvasPathBuilder`（`BeginFigure`/`AddLine`/`AddCubicBezier`/`AddQuadraticBezier`/`AddArc`/`EndFigure`）+ `CanvasFigureLoop`/`CanvasGeometryCombine` |
| `Matrix5x4Factory.cs`（新） | 打包类型没有 20 参构造，用字段初始化补上；`HDR10GammaEffect`、`ImageViewWindow2` 三处改用工厂 |
| `CanvasEnums.cs` | 补 `CanvasTextAntialiasing`/`CanvasWordWrapping`/`CanvasLineSpacingMode`/`CanvasDrawTextOptions` |
| `CanvasTextLayout.cs` | `CanvasTextFormat` 补 `FontStretch`/`FontStyle`/`LineSpacing`/`LineSpacingMode`/`LocaleName`/`Options`/`WordWrappingMode` |
| `CanvasDrawingSession.cs` | 单参 `DrawImage`、`TextAntialiasing`、`Units` |
| `CanvasBitmap.cs` / `CanvasCommandList.cs` / `CanvasRenderTarget.cs` | 实现 `IGraphicsEffectSource`；`CreateDrawingSession(Color)`；`CanvasRenderTarget(device, w, h, dpi)` |

**仍剩的簇（按条数）**：`CoreDispatcher` facade 42、`ControlStoryboardAction`/`DependencyObjectCollection` 60、`CanvasBitmap → IGraphicsEffectSource` 36（本轮改了声明，需再确认生成两遍的计数）、`double → uint` 20、`CanvasTextLayout.LineMetrics` 10、`CanvasGradientStop` 10、`IDirect3DDevice` 10、`PickerLocationId` 8。这些是**真实的 Win2D/Codec 表面积**，与投影问题无关；Matrix5x4 只是先前把这一层挡住的那一个符号。

**历史上的唯一编译阻塞（记录）**（spike 剩余 23 个错误全是它，8 处使用点）。四组实测：

1. 在应用内声明 `public struct Matrix5x4` → 618 错误级联。
2. fork Uno 把 `src/Uno.UI.Composition/Win2D/Microsoft/Graphics/Canvas/Effects/Matrix5x4.cs` 改 `public`（fork `5234ceea`）并整块替换 `Uno.UI.Composition.dll` → 329 错误级联；**换回未打补丁的同源构建也 329**，证明整块替换本身不成立（该组件产物含 `Uno.UI.Composition.Managed.dll` 分体，与包内布局不兼容）。
3. fork 改 `internal` + `[assembly: InternalsVisibleTo("Starward.LinuxApp")]` → 只剩 21 个 `CS0053`；但把 `ColorMatrixEffect.ColorMatrix` 或 `ColorMatrixEffect` 改 `internal` 又回到 310–329 级联。
4. 兄弟程序集只放 `public struct Matrix5x4`、Uno 保持原包 → 330 级联。

级联的共同形态：`CoreDispatcher`/`Color`「在未引用的程序集 `Uno` 中定义」、`DrawImage` 少重载、`CanvasBitmap → IGraphicsEffectSource` 转换失败、XAML 生成物 `CS1009`。判定为 **iOS/WinRT 投影对同名类型的再声明过敏**，与成员内容无关（改名 `CanvasEffectGraphShim` 即消失）。

**上面那段级联的真相（2026-12-08 实测）**：两个 XAML/绑定生成器缺陷叠加成的假象，不是投影对同名类型过敏。

1. **x:Bind 实参字面量不转义**（已补，见 `uno-patches/xbind-literal-escaping.patch`，fork `df3e7962`）：`DailyNoteButton.xaml:483` 的 `ToString('HH\:mm', x:Null)` 被原样写进生成代码，产出 `var arg0 = "HH\:mm";` → `CS1009 无法识别的转义序列`。生成失败后 XAML 那一遍整体作废，才有 `Uno` facade、`DrawImage` 重载、`ControlStoryboardAction` 等一连串下游错误。修法：`XBindExpressionParser.EscapeLiteral` 在拼进生成代码前把 `\` 与 `"` 转义。
2. **`ShiyuDefensePage.xaml` 仍报 `UXAML0001: Invalid identifier character -`**（`BuildExtendedProperties@6744`），未修，暂按构建排除处理（见 §2.2 排除表）。同一文件里有 `{x:Bind BeginTime.LocalDateTime.ToString('yyyy-MM-dd', x:Null)}`。

**2026-12-08 02:45 的新证据**：fork 里 `Matrix5x4` 源文本本来就是 `public`（`src/Uno.UI.Composition/Win2D/Microsoft/Graphics/Canvas/Effects/Matrix5x4.cs:6`），但发布的 `Uno.UI.Composition.dll` 里 `ColorMatrixEffect` 是 `internal`、整族类型都被压过可见性；把 fork 单件编译出的 dll 换进包目录后 spike 从 3 涨到 311（`Window.As`、`CanvasDrawingSession.TextAntialiasing`、`ShadowEffect`、`DrawImage` 单参重载等全丢），说明**只换 `Uno.UI.Composition.dll` 会让编译器改用另一套 Win2D 投影**，必须整包重建。另试 `using Matrix5x4 = Starward.Linux.Drawing.EffectColorMatrix;`（`#if STARWARD_LINUX` 包裹）＋定义 `STARWARD_LINUX`：`CS0122` 消失，但冒出 42 处 `CoreDispatcher`/`Color` 的 `Uno` facade 错误与 40 处 `ControlStoryboardAction` 转换错误——即同一批投影级联。结论：`Matrix5x4` 只是引信，正解是**整包重建 Uno（本地 NuGet feed 覆盖 7.0.65）**，而不是单件替换或类型别名。

**解法（2026-12-08 02:50，已接入）**：不去重建 Uno，而是把**已发布包里的可见性**改回来 —— `tools/ilpatch`（Mono.Cecil）把 `Microsoft.Graphics.Canvas.Effects.Matrix5x4` 及其构造/字段从 `internal` 改成 `public`，`tools/patch-uno-matrix5x4.sh` 负责备份原件（`.upstream`）并重复执行。改完 `CS0122` 全部消失，**投影级联也没有出现**（对比：单件换 fork 构建的 dll 会 3→311，类型别名会 42 处 `CoreDispatcher` facade —— 两条都不是正路）。

**先前单件替换失败的机理**：fork 构建产物的 `AssemblyRef` 指向 facade 名 `Uno, Version=255.255.255.255`，而发布包是经 Uno 打包管线合并过的，两者不自洽；因此「整包重建」要连带跑 Uno 的打包脚本，代价远高于 IL 级可见性修正。

**因此 `Matrix5x4` 的可访问性问题仍然存在**（已被上面解法取代，保留原文以记录推理过程）：只要给它一个可见的公开定义（应用内或兄弟程序集），编译就退回投影类型并报上百个 `Uno` facade 错误；`internal` + `InternalsVisibleTo` 可行但会撞 `CS0053`。下一步要么把 Uno 的投影改正（`Uno.UI.Composition` 整块重建而不是换单个 dll），要么按上游允许的方式绕开这三处使用点。

## 2.5 `Starward.Codec`：改回引用原版（2026-12-09 定案，2026-12-13 落地）

事实（2026-12-09 本机实测，取代 2026-12-08「必须重写」的判断）：

- 包内容 `lib/net10.0-windows7.0/Starward.Codec.dll`（约 133 KB）+ `.xml`，程序集只引 `System.*`，**WinRT/COM 计数为 0** —— 它是**纯托管壳**，不是 Windows 专属实现。
- `DllImport` 目标及次数：`jxl` 101、`avif` 95、`uhdr` 43、`lcms2` 9、`jxl_threads` 9、`jxl_cms` 1，另加 Media Foundation 的 `VP9DecoderMFT.dll` 4 处。
- 本机已装 `libjxl 0.13.0`、`libavif 1.4.2`、`lcms2 2.20`；`libultrahdr 2.0.2` 在 `extra` 仓库（`pacman -S libultrahdr` 即可），不再是"缺库降级"。

**结论**：`src/Starward.Linux.Codec/`（161 个反编译 `.cs`）**删掉**，改为：

1. `PackageReference Include="Starward.Codec" ExcludeAssets="all"` + `<Reference Include="…/lib/net10.0-windows7.0/Starward.Codec.dll" />`；
2. 装 `libjxl`/`libavif`/`lcms2`/`libultrahdr`，在 `Starward.Linux` 里装一个 `DllImportResolver`（`jxl`→`libjxl.so.0.13` 等）；
3. Media Foundation 的 VP9 路径加平台缝，改走 ffmpeg（`libavcodec`）。

上游 `Features/Codec/*.cs` 调用点一行不改。

**2026-12-13 执行结果（本机实测，提交 `fb1080a`）**：

- `src/Starward.Linux.Codec/`（163 个反编译 `.cs`）已删除；原版 `Starward.Codec` 0.5.2 的 dll 放在
  `third_party/Starward.Codec/0.5.2/`（133 632 B，来源 `https://nuget.azure.cn/v3-flatcontainer/starward.codec/0.5.2/`，
  系统没有 `unzip`，用 `bsdtar` 解）。`UpstreamSpike.props` 与测试工程改为 `<Reference Include="Starward.Codec">`，
  因为包只发 `net10.0-windows7.0`，`PackageReference` 在这里还原不了。
- `src/Starward.Linux/Codec/CodecNativeLibraries.cs` 装 `DllImportResolver`，把裸名映射到发行版 soname
  （`jxl`→`libjxl.so.0.13`、`jxl_threads`、`jxl_cms`、`avif`→`libavif.so.16`、`lcms2`→`liblcms2.so.2`、`uhdr`）。
  必须做这层的原因：目标框架是 Windows，.NET 只按 Windows 规则探测（`jxl_threads` → `jxl_threads.dll`），
  **不会**自己补 `lib` 前缀和 `.so` 后缀。注册点在 `src/Starward.LinuxApp/Program.cs` 的 `Main` 首行。
- **解析器管不到的第二种取法**：`JxlParallelRunnerNativeMethod` 用 `NativeLibrary.Load("jxl_threads")`
  （不是 DllImport）取 `JxlThreadParallelRunner`/`JxlResizableParallelRunner`，显式加载不吃解析器。
  `tools/codec-shims.sh` 因此生成一个裸名软链目录（`build/codec-shims/{jxl,jxl_threads,jxl_cms,avif,lcms2}`），
  运行时要出现在 `LD_LIBRARY_PATH` 里；AUR 启动脚本承担这一步（P6）。
- 验收（`tests/Starward.Tests/Codec/CodecPortTests.cs`，真图夹具 `fixtures/codec/{sample.jxl,sample.avif}`，2048×1152）：
  程序集版本 `0.5.2.0`、五个系统库可加载、JXL 解出 2048×1152 且像素非空、AVIF 解出同尺寸；全套 411 个测试绿。
- **UltraHDR 是崩溃点，不是"缺库降级"**：`libultrahdr` 未装时构造 `UhdrEncoder` 抛 `DllNotFoundException`，
  半构造对象在终结器里再碰一次原生库，异常落在终结器线程上没人接 → **进程直接结束**（实测每次全套跑
  `dotnet test` 都 `Test Run Aborted`，`--blame` 每次指向不同测试就是这个原因）。
  已加 `src/Starward.Linux/Codec/UltraHdrSupport.cs`（纯托管能力查询）并在 `ImageSaver.SaveAsUhdrAsync`
  的 `#if STARWARD_LINUX` 分支先查后做，缺库时抛 `NotSupportedException`。上游解码侧
  （`ImageLoader.LoadJpegAsync`）本来就用 `try { } catch { }` 包住 `UhdrDecoder.Create`，无需改。

## 2.6 注册表缝隙（`src/Starward.Linux/Registry/`）

上游 11 个文件、约 60 处调用 `Microsoft.Win32.Registry`，Windows 之外一律
`PlatformNotSupportedException`。做法是**给平台实现起与上游同名的类型**，用 MSBuild 全局 using 别名把它顶到
上游的类型名上，上游一行不改：

```xml
<Using Include="Starward.Linux.Registry.LinuxRegistry" Alias="Registry" />
```

别名优先于 `using Microsoft.Win32;` 引入的类型名，`Registry.CurrentUser.CreateSubKey(...)` 因此直接解析到
Linux 实现。需要命名类型的位置（`RegistryKey key = ...`）在 4 个上游文件里加
`using RegistryKey = Starward.Linux.Registry.LinuxRegistryKey;`，都在 `#if STARWARD_LINUX` 内：
`AppConfig.Configuration.cs`、`GameSelector/FindGamesDialog.xaml.cs`、`Setting/AdvancedSetting.xaml.cs`、
`Helpers/GPUInfoHelper.cs`。

存储分两个 domain（与 wine 的做法一致）：

| 键 | 落盘 | 例子 |
|---|---|---|
| `Software\miHoYo\<游戏名>` 及其子树 | `<data>/prefixes/<folder>/pfx/user.reg` | `GraphicsSetting.KeyPath(biz)` |
| 其它 `HKEY_CURRENT_USER` 键 | `<data>/user.reg`（应用自己的键） | `Software\Starward`、`Software\Classes\Starward` |

`HKEY_LOCAL_MACHINE` 在 Linux 没有对应物：读返回默认值，写抛 `NotSupportedException`；
`GPUInfoHelper` 因此走自己的平台路径而不是 `LocalMachine`。值映射 DWORD→`int`、REG_BINARY→`byte[]`、
REG_SZ→`string`，其余类型抛 `NotSupportedException`。`GetValueNames`/`GetSubKeyNames` 返回 `string[]`
而不是 `IReadOnlyList<string>`，因为上游写着 `string[] names = packages.GetSubKeyNames();`。

顺带修掉 `WineRegistryFile` 两个既有 bug（写这轮测试才暴露，与本次缝隙无直接关系但会让写入静默失真）：

1. `WineRegistryText.FormatValue` 的 DWORD 分支取 `value.DWordValue`（惰性字段，未触发解析恒为 0），
   导致**每次重写都把已有 DWORD 抹成 0**；改为 `FormatDWord(value.GetDWord() ?? 0)`。
2. `RemoveSectionTree` 对 `key` 和 `section.Key` 又各做一次 `UnescapeKey`，`\C`/`\S` 被当转义吃掉，
   `Software\Classes\Starward\shell` 变成 `SoftwareClassesStarwardshell`，前缀匹配永不成立；改为直接比较
   解析后的 `section.Key`（解析器已反转义）。

真机证据（2026-12-08）：`STARWARD_PROBE=upstream-registry` 走上游 `GameSettingService`，输出
`registry read: 1920x1080 fullscreen=True` / `registry write: 2560x1440 fullscreen=False; file says 2560x1440`
/ `registry seam ok`；`tests/Starward.Tests/Registry/LinuxRegistryTests.cs` 6 例覆盖读写、hive 路由、子树删除。

## 2.7 Skia 侧的窗口/显示 API 补齐（fork）

上游页面在 Windows 上直接调 WinAppSDK 的窗口几何与高级色彩 API；Skia 后端这两族都是 `[Uno.NotImplemented]` 生成桩。
两处都在 fork 里实现，而不是给上游加 `try/catch`——异常在这里是「平台不会发生的事」，吞掉只会让页面静默停在初始值。

| 类型 | 上游用法 | fork 实现 | 语义边界 |
|---|---|---|---|
| `Microsoft.UI.Windowing.DisplayArea` | `Primary`、`GetFromWindowId`、`GetFromPoint`、`OuterBounds`、`WorkArea`、`FindAll`（6 个功能） | `src/Uno.WinRT/Microsoft/UI/Windowing/DisplayArea.cs`；`Primary` 由窗口像素尺寸（`DisplayInformation.GetOrCreateForWindowId(AppWindow.MainWindowId)`）推导，`GetFromWindowId` 按窗口中心归属，单显示器模型 | `CreateWatcher()` 抛 `NotImplementedException`；多显示器/热插拔未建模（Linux 多屏后可扩展） |
| `Microsoft.Graphics.Display.DisplayInformation` / `DisplayAdvancedColorInfo` | `CreateForWindowId(WindowId)`、`AdvancedColorInfoChanged`、`GetAdvancedColorInfo()`、`IsAdvancedColorKindAvailable` | `src/Uno.WinRT/Microsoft/Graphics/Display/DisplayInformation.cs` 与 `DisplayAdvancedColorInfo.cs`；报 SDR：sRGB 原色、SDR 白点 80 nit、`MaxLuminance`=80、无 HDR 元数据 | `GetColorProfile()`/`GetColorProfileAsync()` 抛 `NotSupportedException`（无每窗口色彩配置）；`AdvancedColorInfoChanged` 无事件源。HDR 直通归合成器（`requirements.md`） |

投放：`tools/build-uno-fork.sh --package` 负责把 `Uno.WinRT.dll` 写回
`~/.nuget/packages/uno.winrt/7.0.65/{lib/net11.0,uno-runtime/net11.0/generic}/`（原件留 `.upstream`）并覆盖 app 的 `bin/`。
**只改 `lib/net11.0` 不会进 bin**：运行时读的是 `uno-runtime/net11.0/generic` 那份。

## 2.8 上游外壳（`MainWindow`/`MainView`）的 Linux 缝（2026-12-08）

目标：上游 `App.OnLaunched` → `MainWindow` 这一整条链在 Skia 后端上原样跑。
P3 之后这一条链就是应用本身（`dotnet run --project src/Starward`），没有端口壳可退。

> **2026-12-13（P3）**：上游文件里已无条件编译，下表「缝」列写的是**改动位置与现在的实现**，不再是 `#if STARWARD_LINUX` 包裹；`STARWARD_LINUX` 常量已删除。

| 文件 | 上游原本怎么做 | Linux 实现 |
|---|---|---|
| `Features/WindowBase.cs` | `FindWindowEx` 找 `Microsoft.UI.Content.DesktopChildSiteBridge` 的 `InputSiteWindowClass`，`SetWindowSubclass` 装两个子类过程；`UIScale` 取 `GetDpiForWindow`；`Show` 用 `ShowWindow`+`SetForegroundWindow`；`Minimize` 用 `SW_MINIMIZE`；`SetIcon` 用 `LoadIcon(hInstance,"#32512")`；`ShouldAppsUseDarkMode`/`ShouldSystemUseDarkMode` 读 `uxtheme.dll` 的 `#132`/`#138` 序号 | ctor 只保留 `WindowHandle=(IntPtr)AppWindow.Id.Value` 与两个 delegate 赋值；`UIScale => Content?.XamlRoot?.RasterizationScale ?? 1d`；`Show()` → `AppWindow.Show(true); Activate();`；`Minimize()` → `AppWindow.SetPresenter(Overlapped)`（窗口状态归合成器）；`SetIcon()` 只在显式给路径时 `AppWindow.SetIcon(path)`；`ShouldAppsUseDarkMode() => true`、`ShouldSystemUseDarkMode() => Starward.Linux.Platform.DesktopTheme.PrefersDark`（portal `org.freedesktop.appearance color-scheme`） |
| `Features/ViewHost/MainWindow.xaml.cs` | ctor 里 `App.Current.EnsureSystemTray()`；关闭选项 `Exit` 时调 `App.Current.Exit()`；`InitializeMainWindow()` 设 `ExtendsContentIntoTitleBar`/`IconShowOptions`/`PreferredHeightOption`，`WTSRegisterSessionNotification` 订阅会话锁屏，`OverlappedPresenter.IsMaximizable/IsResizable` | 跳过 `EnsureSystemTray()`（托盘归 `src/Starward.Linux/Tray`）；退出走 `Starward.Linux.Platform.AppLifecycle.RequestExit()`（`App.OnLaunched` 订阅后调 `Exit()`）；跳过标题栏三行（装饰归合成器）与 `WTSRegisterSessionNotification`（无会话锁屏事件，`sessionLocked` 恒 false 的代价见下）；`OverlappedPresenter.IsMaximizable/IsResizable` 一并跳过（Skia 后端不提供禁止最大化/缩放） |
| `AppConfig.Common.cs` 静态构造 | `Registry.GetValue` 读 BIOS `SystemBiosVersion` 与 `MachineGuid` | `Starward.Linux.Platform.MachineIdentity`（`/sys/class/dmi/id/bios_version`、`/etc/machine-id`） |
| `AppConfig.Configuration.cs` | 无注册表时的提示走 `User32.MessageBox`；`ConfigPath` 由注册表指向用户数据目录 | `PlatformDialog.Error`（stderr）；`ConfigPath ??= AppDataLayout.ConfigPath`（portable `config.ini`） |

新增移植侧文件：`src/Starward.Linux/Platform/{MachineIdentity,PlatformDialog,AppDataLayout,DesktopTheme,AppLifecycle}.cs`。

**一处资源名坑（已修）**：`src/Starward.LinuxApp/UpstreamSpike.props` 的 `<Page>` 原来带
`Link="Upstream\%(RecursiveDir)…"`，把嵌入资源名变成 `Upstream/Features/...`，而 XAML 里
`<ResourceDictionary Source="/Features/GameSelector/NoAnimationImageExStyle.xaml">` 按**嵌入名**查找，
运行时抛 `Cannot locate resource from 'ms-resource:///Files/...'`（栈首是 `GameSwitcher.InitializeComponent`）。
改成 `Link="%(RecursiveDir)%(Filename)%(Extension)"` 后正常——链接前缀会改资源名，不能随便加。

**第二个依赖约束（`AppBackground`）**：上游页面普遍假设外壳已经创建过 `Features/Background/AppBackground`——
`BackgroundSwitcher..ctor()`（`src/Starward/Features/Background/BackgroundSwitcher.xaml.cs:30`）直接访问 `AppBackground.Current.PropertyChanged`，
而 `AppBackground.Current` 只在它自己的 ctor 里赋值。裸 `Frame` 探针会抛 `NullReferenceException`；
探针现在把窗口内容改成 `Grid{ AppBackground, Frame }`，与真实 `MainView` 的结构一致。

**第三个依赖约束（文字阴影，例外 E1）**：`GameLauncherPage` / `PreDownloadButton` 的 `cu:Effects.Shadow` 会触发
`CommunityToolkit.WinUI.Effects` 的静态构造，而 `AttachedShadowBase` 在 Uno 7 上无法加载（见例外表 E1）。
这两处 XAML 已去掉阴影（4 个属性 + 2 个资源 + 1 个目标 `Border`），阴影属装饰，不影响布局与命令。

**2026-12-12：装饰阴影改回，换成元素级 `ThemeShadow`。** 四个属性位置（`GameLauncherPage.xaml` 的两条提示行、
`PreDownloadButton.xaml` 的图标与文字）现在写 `Shadow="{ThemeResource ThemeShadow}" Translation="0,2,8"`，
用上游 `App.xaml:26` 已有的 `ThemeShadow` 资源做元素投影，不再触发 CommunityToolkit 的静态构造。
差异要记住：上游是**字形投影**（`BlurRadius=8`、`Offset=0,2`，阴影只跟文字走），现在换成**元素投影**
（整块 TextBlock 的轮廓），观感相近但不是同一个东西。真机只验到「页面正常加载、`ThemeShadow` 资源可解析率」，
这两条提示行要特定状态才可见（已安装/可移动盘未连接、预下载队列），没截到实际投影——验收条件仍记在
`status.md` §4 P1 行。等 CommunityToolkit 发布面向 Uno 7 的构建再换回 `AttachedDropShadow`。

**第五个缝（Windows 路径分隔符）**：上游有六处资源路径写死了反斜杠，Linux 上反斜杠是文件名字符而不是分隔符，
`File.Exists` 恒 false，而且**全部静默降级**（没有异常、没有日志），只能靠界面上“少了东西”发现。已按
`#if STARWARD_LINUX` 改成 `Path.Combine(..., "Assets", ...)`：
`Features/Background/BackgroundService.cs:209`（兜底壁纸）、`Features/Gacha/{Genshin,StarRail}GachaService.cs`（抽卡导出模板
`Assets/Template/GachaLog.xlsx`）、`Features/Gacha/ZZZGachaService.cs:376`（`ZZZGachaLog.xlsx`）、
`Features/Update/UpdateWindow.xaml.cs:656`（更新日志样式 `Assets/Web/github-markdown.css`）、
`Features/GameSetting/GenshinHDRLuminanceSettingDialog.xaml.cs:49-51`（HDR 校准三张图 `Scene.jxr`/`Sign.png`/`UI.jxr`）。
同类但**未改**的一处：`Features/GameInstall/CutsceneResourceWindow.xaml.cs:112,114` 的
`YuanShen_Data\StreamingAssets\VideoAssets\StandaloneWindows64` —— 那是**游戏安装目录内部**的 Windows 相对路径，
dwp 前缀下游戏按 Windows 路径寻址，等 `GameInstall` 目录真机验收时再判断要不要转。

**第六个缝（安装路径与磁盘空间，2026-12-08）**：`InstallGameDialog.SetDefaultInstallationPath` 默认根目录取
`Environment.SpecialFolder.ProgramFiles`，Linux 上它是空串，`Path.Combine("", "HoYoGame")` 不是绝对路径，
`Path.IsPathFullyQualified` 为 false → 安装路径框一直空着、`可用空间` 也不显示（`SetInstallationPath` 没被调到）。
`DriveHelper` 同族：`GetDriveAvailableSpace`/`GetDriveFormat`/`GetDriveType`/`IsDeviceRemovableOrOnUSB`/`IsDeviceSeekPenalty`
全部走 `Vanara.PInvoke.Kernel32`（`GetDiskFreeSpaceEx`、`GetVolumeInformation`、`DeviceIoControl` `IOCTL_STORAGE_QUERY_PROPERTY`），
Linux 上直接 `DllNotFoundException`。已按 `#if STARWARD_LINUX` 给两处补实现：

- `Features/GameInstall/InstallGameDialog.xaml.cs`：默认根目录 → `Starward.Linux.Platform.AppDataLayout.DefaultGameRoot`（`~/Games/HoYoGame`）。
- `Helpers/DriveHelper.cs`：可用空间 → `DriveInfo.AvailableFreeSpace`（沿路径向上找到真实挂载点）；文件系统 → `DriveInfo.DriveFormat`；
  类型 → `DriveInfo.DriveType`；可移动介质 → `DriveType.Removable`；寻道开销 → `/sys/block/<dev>/queue/rotational`（`1`=机械）。

**第四个依赖约束（`App.xaml` 资源图）**：`Application.Resources` 里的转换器、画刷、阴影资源来自上游
`src/Starward/App.xaml`，而 head 有自己的 `Application` 类，上游那份资源图在 spike 里只是作为 `Page` 编译进
`Starward.App`，**从来没有被加入到实际运行的那个 `Application` 上**。后果不是“少了个转换器”，而是静默的
错误布局：生成的 `x:Bind` 代码走
`BindingOperations.SetBinding(... Converter = (IValueConverter)ResourceResolverSingleton.Instance.ResolveResourceStatic("BoolToVisibilityReversedConverter", ...))`，
解析不到时 `Converter` 为 null，`false` 被直接赋给 `Visibility`，Uno 的隐式 bool→Visibility 转换把面板收成
`Collapsed`——`GameLauncherPage` 的启动按钮因此只剩齿轮图标、`TextBlock` 实测 0×0（`GameStateIsInstalling` 此时是 `false`）。
修法是 `Starward.LinuxApp/App.xaml.cs` 的 `MergeUpstreamResources()`：`new Starward.App()` 让上游资源图完成解析，
再把**扁平键**逐个并进当时 head 的 `Application.Resources`（`MergedDictionaries` 不并——上游自带的
`XamlControlsResources` 与按功能拆的样式字典会盖住 head 的主题字典，整壳被重绘）。此举赛道内验证：
合并后 `converter=BoolToVisibilityReversedConverter`，按钮文字「开始游戏」正常显示。这条属于**head 侧临时缝**，
上游 `Starward.App` 接管进程后即消失；未改上游任何文件。**2026-12-09：head 取消（`R3.1`），
`MergeUpstreamResources()` 随 `src/Starward.LinuxApp` 一起删除——上游工程即应用工程时资源图本来就在。**

**2026-12-12：这条缝已经拆掉，方式是让 head 的 `App` 直接继承上游 `Starward.App`。** 具体三步：
`src/Starward.LinuxApp/App.xaml` 删除（上游 App.xaml 接管资源图）、`class App : Starward.App`、
构造函数里不再调 `InitializeComponent()`（上游基类构造函数自己调了它，而生成的方法在基类里是
`private`，派生类既调不到也不该重复解析）。副作用是 head 的 `Current` 需要用 `new` 隐藏上游同名属性。
**不要再用「构造第二个 `Starward.App` 实例来取资源」的写法**：`Application` 的构造函数会
`SetCurrentApplication(this)`（`src/Uno.UI/UI/Xaml/Application.cs:788` → `Application.Alc.cs:46`），
`Application.Current` 因此指向那个临时实例，随后 `new Window()` 在 `DisplayInformation.GetOrCreateForWindowId`
里经 `X11Helper.XamlRootHostFromDisplayInformation` 找宿主失败，抛
`InvalidOperationException: X11DisplayInformationExtension couldn't find a X11XamlRootHost.`（`status.md` F61）。

**数据库所有权（2026-12-08 收口）**：上游 `DatabaseService` 与移植侧 `Starward.Linux.Data.StarwardDatabase` 是**同一份 schema
的两次实现**（迁移列表都是 24 条、`user_version` 一致），分叉点只在文件夹：上游取 `AppConfig.UserDataFolder`
（`<data>/Starward/userdata`），移植侧原来取 `Paths.DataDirectory`（`<data>/Starward`）。现在 `src/Starward.LinuxApp/App.xaml.cs`
构造里先 `AppDataLayout.EnsureSeeded()`、再把 helper 指向 `AppDataLayout.UserDataFolder`，两边落到同一个
`StarwardDatabase.db`；上游写的行（`GameEntryService.SetInstallPath`）移植侧立刻可读，反之亦然。
`GameFile.db`（`Starward.GameInstall.GameFileDatabase`）是上游自己的第二个文件，属上游设计，不是移植侧分叉。
移植侧 helper 的最终归宿是随 `src/Starward.LinuxApp/Pages/*` 一起退役，届时只留上游 `DatabaseService`。

**已知代价**：`sessionLocked` 在这条缝下恒 false，锁屏后计时类逻辑不会暂停；需要在 Linux 侧接
`org.freedesktop.login1` 的 `Lock`/`Unlock` 信号才能恢复（未开工，记在 `status.md` §3.5 缺陷表）。

**窗口几何（2026-12-09）**：上游 `WindowBase.CenterInScreen` 用 `AppWindow.MoveAndResize` 摆窗口，Skia 下这颗方法原本是
`[Uno.NotImplemented]` 空操作（fork 已补，见 `patches.md` **P30**）。补完之后还有一个**单位问题**：
`w = width * UIScale`，而 `UIScale` 读 `Content?.XamlRoot?.RasterizationScale`；Skia 宿主要在第一次布局后才给出缩放，
构造期读到 1，于是 1200 DIP 的窗口被当成 1200 物理像素 → 真机上是 960 DIP（量出来 `actual=960x540.8 scale=1.25 appWindow=1200x676`）。
缝：`CenterInScreen` 在 `#if STARWARD_LINUX` 下若 `Content is FrameworkElement && pending.XamlRoot is null`，挂一次
`Loaded` 后重入本方法，等缩放就位再摆。修后 `actual=1200x676 scale=1.25 appWindow=1500x845`，kwin-mcp 读到
`frame (168,94,1200x704)`。

**图片尺寸（2026-12-09）**：上游 `sc:CachedImage`（`src/Starward/Controls/CachedImage.cs`，继承 `Scighost.WinUI.ImageEx`）
在模板 `Grid Width="120" Height="120"` 里只给 `Width="120"`、`Height` 交给内容；WinUI 用解码后的位图尺寸决定高度，
而 Skia 侧 `Image` 的自然尺寸是 0 → 一批 tile 实测 `120x0`（不显示）。本地 `src/Starward.Compat/ImageEx/ImageEx.cs`
补两件事：位图解码后按 `PixelWidth/PixelHeight` 把宽高比落成显式 `Height`（`AdoptBitmapAspect`，含「首次布局前宽度为 0
就等 `SizeChanged`」与「缓存文件同步解码、`ImageOpened` 早于挂监听」两条路径），以及在 `OnApplyTemplate` 里重试
`UpdateImage()`（虚拟化容器可能在首次 `Loaded` 之后才应用模板，原实现只认 `Loaded`）。修后同批 tile 实测 `120x67`，
真机截图里底部游戏缩略图正常显示。

**图片尺寸改法订正（2026-12-12）**：上面「落显式 `Height`」是**权宜解**，它让控件忽略父级给的格子——
上游模板是 `Grid Width="120" Height="120"` + `Stretch="UniformToFill"`，要求放大居中裁切，落显式高度后变成
`120x67` 的一条扁图。现在改为 `ImageEx` 重写 `MeasureOverride`：**宽度/高度任一方向父级给了有限约束就用它**
（模板格子的 120×120 因此生效，`UniformToFill` 在里面裁切），只有**父级没约束的方向**才用解码后的位图比例兜底
（Skia 的 `Image` 自然尺寸为 0，这一步不能省）。`AdoptBitmapAspect` 不再写 `Height`，只记 `_pixelAspect` 并
`InvalidateMeasure()`。真机：12 个 tile 全部 `120x120`，`ImageEx src=… size=120x120 want=120xNaN`，
背景 `AppBackground` 的 `ImageEx` 仍是 `1200x676`（父级两向都约束）；截图见 `status.md` §4 P1 行。

**模糊（2026-12-09，实测结论：可用）**：`AcrylicBrush` 在 Skia 下 `AlwaysUseFallback=False`、`BackgroundSource=Backdrop`
（`src/Uno.UI/UI/Xaml/Media/AcrylicBrush/AcrylicBrush.cs`），走 `Microsoft.UI.Composition.AcrylicMaterialBrush`
→ `SkiaDrawingSession.DrawEffectBackdrop`（`src/Uno.UI.Composition.Skia/Composition/Uno/Drawing/SkiaDrawingSession.cs:79`）。
A/B 取证用 `STARWARD_PROBE_PAGE=acrylic`：棋盘背景上同尺寸两块，左边 `AcrylicBrush`、右边 `SolidColorBrush`，
左边棋盘格化成平滑渐变、右边保持锐利边界 → 模糊确实在跑。上游观感偏实心，是 `CustomAcrylicBrush` 的
`TintOpacity=0.6` 与深色缩略图叠加的结果，不是移植缺失。


## 2.9 游戏启动链路：`UseShellExecute + runas` 在 Linux 上等于什么都没做（2026-12-08）

**现象**：上游 `GameLauncherPage` 的「开始游戏」点下去毫无反应，没有异常、没有日志、没有进程。
`GameLauncherPage.StartGameAsync`（`src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:591`）
把异常写成 `LogError(ex, "Start game")`，`FileNotFoundException` 还会静默转 `CheckGameVersion()`，所以只能靠观测。

**根因**：`GameLauncherService.StartGameAsync`（`src/Starward/Features/GameLauncher/GameLauncherService.cs:448`）
在找不到 exe 时会 `verb = "runas"`，随后 `Process.Start(new ProcessStartInfo { UseShellExecute = true, Verb = "runas", … })`。
Windows 上这是 UAC 提权；Linux 上 .NET 把 `UseShellExecute` 交给 `xdg-open`，于是「启动游戏」变成「用默认程序打开这个 .exe」。
探针直调服务返回的就是 `service returned xdg-open pid=…`——**这就是 Linux 上唯一的失败点**，exe 探测与参数拼接都是对的。

**缝**：同一处加 `#if STARWARD_LINUX` 分支，交给新增的 `src/Starward.Linux/Games/GameLaunch.cs` 的
`GameLaunchService.StartAsync(gameId, exe, arguments, ct)`：

| 步骤 | 做法 |
|---|---|
| 选运行时 | `RuntimeCatalog(ProtonLocator, PrefixMetadataStore, paths.PrefixesDirectory).Runtimes()` 取第一个 `IsUsable`；没有就抛 `InvalidOperationException`（提示去「运行环境」页） |
| prefix / client | `<data>/prefixes/<GameId.Id>`、`<data>/steamclient`，都 `Directory.CreateDirectory` 兜住 |
| 计划 | `ProtonSession.Build(ProtonLaunchRequest(...))` → argv（`waitforexitandrun <exe> …`）、env、要剔除的变量 |
| 参数 | 上游给的是一个字符串（Windows 口径），`SplitArguments` 只处理「双引号包住空格」这一档 |
| 拉起 | `ProcessRunner(new RuntimeExecutablePolicy([runtime.RootDirectory])).Start(request, <prefix>/logs)` |
| 判定 | proton 退出码恒 0，用 `ProcessWatcher.WaitForAsync(prefix/pfx, exe 名匹配, 90 s)` 看进程；命中就 `Process.GetProcessById` 交回上游（供 `_playTimeRecorderService` 记账），没命中交回 proton 进程 |

**真机证据**：`STARWARD_PROBE_PAGE=launcher STARWARD_PROBE_INSTALL=/home/qie2035/Games/hk4e_cn STARWARD_PROBE_INVOKE=1`
（探针在主线程执行 `ClickStartGameButtonCommand`）→ 进程链 `wineserver → winedevice.exe → YuanShen.exe`，
真实客户端 7.2.0 弹用户协议（`screenshots/upstream-launcher-genshin-7.2.0.png`）。

**测试工具事实（2026-12-08 18:05 更正）**：应用**不是** Wayland 原生窗口——Uno 7.0.65 只有 X11 宿主
（`Uno.UI.Runtime.X11.X11ApplicationHost`），窗口挂在 Xwayland 上（`xwininfo` 里是
`0x1600002 "Starward upstream probe" 1024x640+448+213`）。所以三条注入路径都能用，前提是环境变量齐全
（`DISPLAY=:0`、`XAUTHORITY=/run/user/1000/xauth_wYfiYb`、`XDG_RUNTIME_DIR=/run/user/1000`、`WAYLAND_DISPLAY=wayland-1`）：

- `xdotool`（XTest）：`mousemove 900 500 click 1` → 探针 `pointer pressed 541.6,329.6`；
- `kwin-mcp`（KWin EIS，逻辑坐标）：`session_connect(wayland_display="wayland-1", dbus_address="unix:path=/run/user/1000/bus")`
  → `window_geometry`（1024×640 物理 = 819×512 逻辑，缩放 1.25）→ `focus_window` → `mouse_click` → `pointer pressed 541.6,389.6`；
- `dotool`（uinput，账号需在 `input` 组、`/dev/uinput` 可写）：`printf 'click left\n' | dotool` 同样生效，与合成器无关。

另一条前置条件：跑的必须是**带 `-p:EnableUpstreamSpike=true` 构建的**探针二进制，默认构建会覆盖 `bin`，
起的是移植侧外壳、没有事件处理，日志必然 0 条。历史上「xdotool 永远点不到」「GUI 注入不可用」两版结论都是这么来的。

## 2.10 逐页扫描：功能页在 Skia 侧的可实例化范围（2026-12-08）

`src/Starward.LinuxApp/Probes/PageSweep.cs` 固化了 17 个功能页，探针 `STARWARD_PROBE_PAGE=sweep` 逐页
`Frame.Navigate(type, GameId.FromGameBiz(biz))` 后采样 3 s，用来回答「哪个目录的页面真的能建起来」。
这一步证明的是 **XAML 实例化 + 首次布局**：17 页全部 `navigate=True`、`size=819x512`（逻辑窗口客户区）。
**它不证明数据面**：统计类页面要登录态、截图页要游戏在跑、抽卡页要 WebView 登录，都还没验，所以目录状态仍记
「已纳入编译」，不升「能运行」。

| # | 页面 | 目录 | 结果 |
|---|---|---|---|
| 1 | `GachaLogPage` | Gacha | 渲染 819×512 |
| 2 | `GenshinBeyondGachaPage` | Gacha | 渲染 819×512（曾因子路径 `Pivot` 的 NRE 失败，见下） |
| 3 | `SelfQueryPage` | SelfQuery | 渲染 819×512 |
| 4 | `TravelersDiaryPage` | GameRecord | 渲染 819×512 |
| 5 | `ScreenshotPage` | Screenshot | 渲染 819×512 |
| 6 | `SettingPage` | Setting | 渲染 819×512 |
| 7 | `GameRecordPage` | GameRecord | 渲染 819×512 |
| 8 | `TrailblazeCalendarPage` | GameRecord | 渲染 819×512 |
| 9 | `ForgottenHallPage` | GameRecord | 渲染 819×512 |
| 10 | `PureFictionPage` | GameRecord | 渲染 819×512 |
| 11 | `ApocalypticShadowPage` | GameRecord | 渲染 819×512 |
| 12 | `SimulatedUniversePage` | GameRecord | 渲染 819×512 |
| 13 | `ChallengePeakPage` | GameRecord | 渲染 819×512 |
| 14 | `StygianOnslaughtPage` | GameRecord | 渲染 819×512（曾因 `Segmented` 的样式失败，见下） |
| 15 | `InterKnotMonthlyReportPage` | GameRecord | 渲染 819×512 |
| 16 | `ShiyuDefensePage` | GameRecord | 渲染 819×512 |
| 17 | `DeadlyAssaultPage` | GameRecord | 渲染 819×512 |

首轮有 2 页失败，各自暴露一个平台缺口，都已修掉（台账 P22–P24）：

| 页面 | 异常 | 根因 | 修法 |
|---|---|---|---|
| `GenshinBeyondGachaPage` | `NullReferenceException` at `Microsoft.UI.Xaml.Controls.Pivot.SynchronizeSelectedItem()` | XAML 里声明 `PivotItem` 并设 `SelectedIndex` 时，`ItemCollectionChanged` 先于 `OnApplyTemplate` 触发，而 `_staticHeader` 在 `OnApplyTemplate` 里才赋值 | fork 的 `Pivot.cs`：方法开头 `if (_staticHeader is null) return;`，并把索引访问改成带 `Children.Count` 的越界保护 |
| `StygianOnslaughtPage` | `MissingMethodException` / `MethodAccessException` | `CommunityToolkit.WinUI.Controls.Segmented` 的 Uno 资产（8.2.251219）编自 Uno 6：`Background` setter 编成 `FrameworkElement.BackgroundProperty`（该 DP 在 `Control`/`Panel`/`Border` 上），且 `FrameworkTemplateBuilder` 还叫 `Microsoft.UI.Xaml.FrameworkTemplateBuilder`（Uno 7 是 `Uno.UI.FrameworkTemplateBuilder`），四个模板工厂构造函数在 Uno 里是 `internal` 而 WinUI 是公开 | `tools/patch-toolkit-segmented.sh`（`ilpatch --retarget-call` 10 处 + `--retarget-type` 1 处）；fork 把 `FrameworkTemplate`/`ControlTemplate`/`DataTemplate`/`ItemsPanelTemplate` 的 `(object?, FrameworkTemplateBuilder?)` 构造函数改 public |

### 2.10.2 首屏数据面：空状态是设计，不是缺陷（2026-12-08）

同一轮扫描顺手把每页首屏的可见文本收集起来（`sweep …: texts=[…]`）。结论是这些页面**都停在各自应有的空状态**，
没有一页是「有数据却显示空白」：

| 状态 | 页面 | 首屏文本（节选） |
|---|---|---|
| 需要登录态 | `GameRecordPage` | 登录 / 战绩 / 开拓月历 / 模拟宇宙 / 忘却之庭 / 虚构叙事 / 末日幻影 / 异相仲裁 |
| 需要本地抽卡记录 | `GachaLogPage`、`GenshinBeyondGachaPage` | 祈愿记录·千星奇域颂愿 / 更新记录 / 设置 / 没有抽卡记录 |
| 需要先取一次数据 | `TravelersDiaryPage`、`TrailblazeCalendarPage`、`ForgottenHallPage`、`PureFictionPage`、`ApocalypticShadowPage`、`SimulatedUniversePage`、`ChallengePeakPage`、`StygianOnslaughtPage`、`InterKnotMonthlyReportPage`、`ShiyuDefensePage`、`DeadlyAssaultPage` | 没有数据 / 刷新（`StygianOnslaughtPage` 只有刷新按钮） |
| 需要用户输入 | `SelfQueryPage` | 账号记录 / 输入 URL |
| 空列表但操作可用 | `ScreenshotPage` | 多选 / 批量转换 / 管理截图文件夹（截图目录为空） |
| 完整可用 | `SettingPage` | 应用设置 / 关于 / 常规 / 下载 / 文件管理 / 游戏截图 / 键盘快捷键 / 手柄增强 / 高级 / 工具箱 + 关于页正文 |

所以「功能页数据面」的实际边界是**登录态与游戏数据**，不是 XAML 或布局：这 17 页的渲染与绑定都已经在上游代码手里跑通了。

### 2.10.1 设置子页的数据面（2026-12-08）

`STARWARD_PROBE_PAGE=setting-pages` 依次把 `SettingPage` 的九个子页挂进同一个 `Frame`，2.5 s 后收集
「可见且宽度 > 0、去重后前 12 条」文本（`SummarizeTexts`）。这回答的是「渲染出来了但值是空的」那类问题：

| 子页 | 真机读到的值（`XDG_DATA_HOME=/tmp/up-set`） |
|---|---|
| `AboutSetting` | 当前版本 `0.1.0`、检查更新、项目主页/反馈问题/更新记录/隐私策略/赞助开发者 |
| `GeneralSetting` | 语言「跟随系统」、关闭窗口选项「最小化到系统托盘 / 完全退出」、系统功能提示（透明效果、动画效果） |
| `DownloadSetting` | 速度限制 `0 KB/s`（0 = 不限速） |
| `FileManageSetting` | 数据文件夹 `/tmp/up-set/Starward/userdata`、备份数据库、删除所有设置、日志、缓存 |
| `ScreenshotSetting` | 截图目录 `/tmp/up-set/Starward/userdata/Screenshots`、格式和质量、色彩管理、快捷键说明 |
| `AdvancedSetting` | 「已是安装版或运行在移动存储设备中，无需转换」——`ShowPortableMigration = AppConfig.IsPortable && !IsAppInRemovableStorage`，Linux 上没有 `Starward.exe`/`version.ini` 同级文件，所以走的就是非便携分支（`AppConfig.Configuration.cs:37`、`:63`） |
| `ToolboxSetting` | 抽卡记录导入导出 UIGF v4.2、绝区零抽卡物品图片、图片浏览器 |
| `HotkeySetting` | 打开主窗口/游戏截图快捷键、单键快捷键需要管理员权限的说明 |
| `GamepadControlSetting` | 手柄增强（已禁用/已启用）、模拟输入、按键映射、Xbox 协议提示 |

结论：设置面**不依赖登录态，数据全部为真实值**，且路径全部落在 `AppDataLayout` 给出的 `<data>/Starward/userdata` 之下——
这与 §2.8 的数据库所有权一致。`AdvancedSetting` 的「已是安装版」是上游非便携分支的固定文案，Linux 上不会出现
「转换为安装版」按钮，属语义合适的降级，不登记为例外。

`tools/ilpatch` 本轮新增的能力（以后查「第三方预编译 XAML 引用了 Uno 已改名/降可见性的东西」直接用）：

| 模式 | 用途 |
|---|---|
| `--find-type <dll\|dir> <fullName>` | 扫 `TypeReferences`，找出哪个程序集引用了某个类型，避免在十六进制里猜 |
| `--retarget-type <dll> <from> <to>` | 改类型引用的命名空间/名字（`module.GetTypeReferences()`） |
| `--retarget-call <dll> <From::method> <To::method>` | 改调用目标的 `DeclaringType`（保留调用形态与返回类型） |

## 2.11 会话锁屏信号：`WTSRegisterSessionNotification` → login1（2026-12-08）

上游 `src/Starward/Features/ViewHost/MainWindow.xaml.cs:224` 在 `WM_WTSSESSION_CHANGE` 里收到 `WTS_SESSION_LOCK`
就给 `AppBackground` / `GameBannerAndPost` 发 `MainWindowStateChangedMessage { SessionLock = true }`（暂停视频背景）。
Windows 上这条链路靠 `WTSRegisterSessionNotification(WindowHandle, 0)`，Skia 侧没有消息循环，之前只能跳过，
于是 `sessionLocked` 恒 false。

| 项 | 实现 |
|---|---|
| 信号源 | D-Bus `org.freedesktop.login1.Manager` 的 `Lock` / `Unlock` 信号（`loginctl lock-session`、GDM、KDE、swaylock 脚本都会发；契约来自 login1 规范，不看合成器实现） |
| 实现 | `src/Starward.Linux/Platform/SessionLockMonitor.cs`：`Lazy<Task>` 保证只连一次，`AddMatchAsync(MatchRule)` 各订阅一个信号，事件 `Locked` / `Unlocked`；任何失败只打一行 stderr，不让启动路径抛 |
| 上游缝 | `src/Starward/Features/ViewHost/MainWindow.xaml.cs` 的 `#if STARWARD_LINUX` 分支：订阅 `Locked` 后发同一条 `MainWindowStateChangedMessage`，再 `_ = SessionLockMonitor.StartAsync()` |
| 真机证据 | `STARWARD_PROBE=session-lock`（探针启动后监听 15 s）+ `gdbus emit --session --object-path /org/freedesktop/login1 --signal org.freedesktop.login1.Manager.Lock` → 日志依次 `[session] listening` / `[session] lock` / `[session] unlock` / `[session] done` |

注意：用 `gdbus emit` 注入是为了在不锁真实桌面的前提下验证订阅，**真实设备上的发信号方是锁屏程序**；
这也是验收口径里「按契约订阅、按实测证据记录」的例子。

## 2.12 WebView provider 的两个实测缺口（2026-12-08）

2026-12-08 早先关于 WebView 的结论（白屏、自建件不可用）起飞于一次被撤下的登录页取证，全部作废后重测。
现在的证据分两层：**provider 本身**与**上游消费者**。

| 层 | 结论 | 证据 |
|---|---|---|
| provider 渲染 | 正常 | `STARWARD_PROBE=webview-retest STARWARD_PROBE_PAGE=local`：本地页中文 + 每 500 ms 的 JS 计时都画出来（截图色数 240，背景 `#102030`）；`STARWARD_PROBE_PAGE=filter` 打开真实过场动画页（`starward-static.scighost.com`），整页版式与中文均正确。包内官方 `Uno.UI.WebView.X11.dll` 与本地 Debug/Release 构建件结果一致 |
| 上游消费者 | 打开即关 → 已修（P29） | 未实现 `ISupportsWebViewProfile` 时，`CutsceneResourceWindow` 在 `Profile.PreferredColorScheme = …` 抛 `NotImplementedException`，被 `catch` 吞掉后 `Close()`；补上之后窗口常驻（标题「过场动画资源管理」） |
| 上游消费者 | 页面仍显示「无法连接 Starward」 | 该页用 `fetch("https://starward.local/…")` 与宿主握手；X11 provider 的 `WebResourceRequested` 只在 `ProcessNavigation` 里改写 URI，**子资源请求不进回环服务器**，握手必然超时 |

`PreferredColorScheme` 的实现语义：值会被存下并回读，但 WebKitGTK 的 `prefers-color-scheme` 跟随进程 GTK 主题、
没有 per-view 开关，所以页面配色不会变——这是后端限制，不是占位实现。

要做子资源拦截，得在 provider 里挂 `webkit_web_context_register_uri_scheme` 或 WebKit 的 `send-request` 信号，
属于 provider 级改动（登记为 `status.md` §3 阻塞表 B6，按裁决冻结）。

## 2.13 平台层（`src/Starward.Linux`）的目录性质（2026-12-09 定案）

平台层 18 个目录逐个看过职责，分三类。**判据是"上游有没有对应的 Windows 实现"**：有对应实现而我们另写一套 = 重复实现（路线 B 风险）；上游依赖一个 Windows 专属 API/服务而我们提供 Linux 等价物 = 平台替代（合规）。

| 类别 | 目录 | 说明 |
|---|---|---|
| **平台替代**（保留） | `Capture`（`org.freedesktop.portal.Screenshot`）、`Web`（回环静态宿主）、`Imaging`（缩略图）、`Gamepad`（`KEY_*`/evdev 映射）、`Update`（AUR RPC）、`Widget`（Skia 卡片渲染）、`Accounts`（Wine 账号快照） | 上游对应 Windows 实现：WinRT 截图/`WebResourceRequested`/WIC/GameInput/自更新/Widget 宿主/注册表凭据。我们不再实现"同样的功能层"，只提供被调用的系统能力 |
| **删除** | `Passport` | 登录冻结（`R8.1`/`R8.5`），无调用方 |
| **改法** | `Data`（应改成构建期生成的 schema，不手写） | 现为手写模型，上游 `Database` 已有权威 schema |
| **待定案** | `Gacha`、`GameRecord`、`SelfQuery`、`PlayTime`、`Settings`、`Ui`、`Hosting`、`GameInstall`、`Background` | 这九个目录里有的是"服务封装"（可能重复），有的是"页面壳"（路线 B 产物）。逐个按"上游是否已有同名服务/页面"判定：有 → 删；没有且是平台必须 → 留下并写入上表 |

待定案的逐个结论在 P4 验收时落到本表，不留"以后再判"。

## 2.14 head 提供的类型（上游依赖倒置，删 head 前必须处理）

上游代码直接引用了 head 里的类型，这些是 `R3.1` 落地前必须迁走的**最后一批**：

| 上游文件 | 引用 | 迁到 |
|---|---|---|
| `src/Starward/Features/Codec/HDR10GammaEffect.cs` | `using Starward.Linux.Drawing`（`Matrix5x4Factory`、`EffectColorMatrix`） | `src/Starward.Linux/Drawing/` |
| `src/Starward/Features/Screenshot/ImageViewWindow2.xaml.cs` | 同上 | 同上 |

检查方法（删 head 前跑一遍，必须为空）：`grep -rn "Starward\.LinuxApp" src/Starward src/Starward.Core src/Starward.GameInstall src/Starward.Language`。

## 3. 例外表（临时实现）

| 上游位置 | 做不动的具体原因 | 临时实现 | 回退条件 | 状态 |
|---|---|---|---|---|
| `Features/Passport/HypLoginWindow.xaml(.cs)` | WebKitGTK 无法在同一 URL 内替换响应，页面 origin 必变，HYP 登录页的同源 API 调用随之失效（证据：`webkitgtk-issue.md`） | `src/Starward.LinuxApp/Pages/HypLoginPage.xaml(.cs)` | WebKitGTK 提供响应替换能力，或改用原生 HYP 客户端后由该客户端承担 | 临时 |
| `Features/Overlay/*` | Linux 无游戏内网页覆盖层等价实现（gamescope/MangoHud 只是帧率叠加） | 无 | 平台出现等价能力 | 平台缺失（已在验收表 🚫） |
| `Features/Codec/*`（Win2D 绘制部分） | Win2D 为 Windows 专属 | `src/Starward.Linux/Imaging/*`（SkiaSharp） | 无（绘制后端替换属长期方案，须按文件登记替换明细） | 临时 |
| `Features/Screenshot/*`（Win2D 绘制部分） | 同上 | `src/Starward.Linux/Imaging/*` | 同上 | 临时 |
| `Features/Widget/WidgetComServer.cs` | 通过 COM 注册 widget provider 类并由系统唤醒，非 Windows 平台没有该激活模型 | `src/Starward.LinuxApp/Widget/WidgetComServer.cs`（`Start()` 返回 false，`ResetTimer()` 空转） | Linux 出现桌面小组件宿主 | 平台缺失 |
| `Microsoft.Windows.Widgets.Providers`（WinAppSDK 小组件 API） | 只有 Windows 提供 | `src/Starward.LinuxApp/Widget/WidgetProvidersShim.cs`（同名类型，`WidgetManager` 恒返回空表、更新丢弃） | 同上 | 平台缺失 |
| `Features/Screenshot/ScrollViewerExtensions.cs` | 直接读 WinRT 私有接口（`7cc9bcb8-…`）的原始 vtable，WinRT 之外不存在 | `src/Starward.LinuxApp/Screenshot/ScrollViewerExtensions.cs`（恒 false、设置空转） | 出现受支持的“缩放时忽略滚轮”手段 | 临时 |
| `Starward.Codec.VP9Decoder`（Media Foundation 变换注册） | MF 变换只在 Windows 存在 | `src/Starward.Linux.Codec/VP9Decoder/VP9Decoder.cs`（四个入口返回 `E_NOTIMPL`，VP9/视频背景不可用） | 有 libvpx/Skia 版解码器 | 平台缺失 |
| `Microsoft.Windows.Storage.Pickers`（WinAppSDK 1.7 文件选择器） | WinAppSDK 专属命名空间，Uno 未提供 | `src/Starward.LinuxApp/Storage/Pickers.cs`（转发到 Uno 的 `Windows.Storage.Pickers`，经 portal 弹窗；忽略 `WindowId`，不做所属窗口模态） | Uno 提供原生实现 | 临时 |
| `Features/GameLauncher/GameLauncherPage.xaml`、`Features/GameInstall/PreDownloadButton.xaml`（文字阴影） | `cu:AttachedDropShadow` 在 Uno 7 上**运行时不可加载**：`CommunityToolkit.WinUI.Extensions` 8.2/8.3 的 `net9.0` 构建引用 `Microsoft.UI.Xaml.IDependencyObjectStoreProvider` 与 `DependencyObjectStore`，这两个类型在 Uno 7 已被删除（`ilspycmd -l i` 为空）；8.2 与 8.3 都一样，升版本不解决 | **2026-12-12 改为元素级补偿**：删掉 4 处 `cu:Effects.Shadow` 与两处 `AttachedDropShadow` 资源（含 `Border_TextShadowTarget`），四个位置写 `Shadow="{ThemeResource ThemeShadow}" Translation="0,2,8"`（上游 `App.xaml:26` 已有该资源）。差异：上游是字形投影、现在是元素轮廓投影 | CommunityToolkit 发布面向 Uno 7 的构建 | 临时（例外 E1）。元素级补偿已落地、页面加载无误，但两条提示行要特定状态才可见，实际投影未截到（`status.md` §4 P1 行） |
| `Microsoft.Graphics.Canvas.Brushes` | Win2D 命名空间，Uno 无同名空间 | `src/Starward.LinuxApp/Drawing/CanvasBrushes.cs`（只声明空命名空间，上游只用 XAML 画刷） | 上游用到具体 Win2D 画刷类型 | 临时 |

## 4. 现有临时页面清单（路线 B 产物，只用于验证平台层）

| 我们手写的页面 | 对应的上游功能 | 处置 |
|---|---|---|
| `Pages/LauncherPage.xaml(.cs)` | `Features/GameLauncher` | 待上游页面替换 |
| `Pages/GachaPage.xaml(.cs)` | `Features/Gacha` | 待上游页面替换 |
| `Pages/GameRecordPage.xaml(.cs)` | `Features/GameRecord` | 待上游页面替换（登录搁置期间保留只读角色/便笺） |
| `Pages/SettingsPage.xaml(.cs)` | `Features/Setting` | 待上游页面替换 |
| `Pages/NoticesPage.xaml(.cs)` | `Features/GameLauncher`（公告面板） | 待上游页面替换 |
| `Pages/SelfQueryPage.xaml(.cs)` | `Features/SelfQuery` | 待上游页面替换 |
| `Pages/HypLoginPage.xaml(.cs)` | `Features/Passport` | 例外表第 1 行，登录搁置期间冻结 |
| `Pages/WebViewProbePage.xaml(.cs)` | 无（探针） | 保留为诊断工具 |
| `Pages/EnvironmentPage.xaml(.cs)` | `Features/Setting`（运行环境区） | 待上游页面替换 |

**2026-12-08 03:13 第 10 轮：370 行**。新增：

| 改动 | 作用 |
|---|---|
| `tools/mkfacade` + `tools/make-uno-facade.sh` + `src/Starward.LinuxApp/facade/Uno.dll` | 生成 `Uno` 类型转发门面，`CS0012 CoreDispatcher/Color` 一类 60 个错误清零（CommunityToolkit 的 `net9.0` 口味按 Uno 6 的门面名编译） |
| `CanvasTextLayout.LineMetrics` + `CanvasLineMetrics` | 控件文本绘制按行取基线 |
| `CanvasGradientStop`（`Microsoft.Graphics.Canvas.Brushes` 命名空间）| 卡面渐变色标 |

**剩余 148 行的主簇**：`ControlStoryboardAction` → `DependencyObject` 60（生成器解析到 HotDesign 的设计时 `Microsoft.Xaml.Interactivity`，与 Uno 的 `DependencyObject` 不同族）、`double → uint` 20、`CanvasDevice → IDirect3DDevice` 10、`CreateDrawingSession` 单参 8。

**`ControlStoryboardAction` 一族（60 行）的定性**（2026-12-08 03:16，本机实测）：

- Uno 版 `Microsoft.Xaml.Interactivity.dll`（包 `Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI` 3.0.3）里 `Behavior`、`ControlStoryboardAction` 的基类都是 **`System.Object`**（用 dnfile 读 TypeDef 的 `Extends` 确认），不是 WinUI 里那样继承 `DependencyObject`。
- 而 Uno 的 XAML 生成器给 `Interactivity:Interaction.Behaviors` 生成的代码写的是 `Actions = { new ControlStoryboardAction { … } }`，`Actions` 的类型是 `DependencyObjectCollection<DependencyObject>` → 永远转不进去。
- 最小复现（`src/Starward.LinuxApp/_probe.cs`，验完即删）：`var a = new Microsoft.Xaml.Interactivity.ControlStoryboardAction(); Microsoft.UI.Xaml.DependencyObject d = a;` → `CS0029`。
- 定性：这是**依赖缺口**（Uno 侧的行为库与自己的生成器不自洽），不是上游代码问题。修法方向是给该程序集打 IL 补丁、把 `Behavior`/`TriggerAction` 的基类改成 `Microsoft.UI.Xaml.DependencyObject`（并让 `.ctor` 改调基类构造），登记为 P15；不打这个补丁，这 60 行不会消失。

**第 11 轮（2026-12-08 03:28，本机实测：spike 454 → 254；第 12 轮末 196）**

- 依赖补丁 **P15**：`tools/ilpatch --rebase-behaviors` 把 `Microsoft.Xaml.Interactivity.dll` 里 `Behavior`/`Behavior<T>`/`Trigger`/`Trigger<T>` 及所有实现 `IAction`/`IBehavior`/`ITrigger` 的类的基类从 `System.Object` 改挂到 `Microsoft.UI.Xaml.DependencyObject`，实例构造改调基类构造；`tools/patch-interactivity.sh` 原地打补丁（先备份 `.upstream`）。8 个类型被重挂，`ControlStoryboardAction` 一族 60 行清零。
- Win2D 表面继续补齐（`src/Starward.LinuxApp/Drawing/`）：`BitmapSize`（uint 域，`SizeInPixels` 的返回类型，上游 `uint w = bitmap.SizeInPixels.Width` 依赖它）、`ShadowEffect` + `DrawImage(effect, Vector2 offset)`、`CanvasTextFormat.LineSpacingBaseline`/`CanvasLineSpacingMode`、`CanvasTextLayout.GetCaretPosition`、`CanvasSwapChain.CreateDrawingSession(Color)`、`CanvasDevice.DeviceLost` 改成 `TypedEventHandler<CanvasDevice, object>`（上游处理器就是这个签名）。
- `Microsoft.Windows.Storage.Pickers.PickerLocationId` 公开枚举（原 shim 只在文件内 `using` 别名，上游 `PickerLocationId.ComputerFolder` CS0103）。
- `UpstreamSpike.props` 的 `<Page>` 去掉 `Features\Widget\**` 排除项：Widget 的 XAML 现在参与编译，`GridView_Backgrounds` 一类“生成器没生成字段”的错误消失（净减 8）。
- Codec 反编译源的重复 BOM（`\ufeff` 两层）会让 C# 报非法字符，批量去 BOM 后 `Starward.Linux.Codec` 0 错。
- 生成器遗留问题：`Features/Widget/PointsPanel.xaml` 上 Uno 的 XAML 生成器抛 `Sequence contains more than one matching element`（`XamlFileGenerator.cs:1041`），登记 **P16**；它的 XAML 当前靠 `<Page Remove>` 之外的路径绕过，未修。

**第 12 轮（2026-12-08 03:34，本机实测：254 → 196）**

- `SkiaEffect` 实现 `IDisposable`（Win2D 的效果都是 `using var`），`CanvasTextFormat` 亦然；`CanvasCommandList` 补 `IGraphicsEffectSource`；`CanvasDrawingSession` 增 `DrawImage(SkiaEffect)` 与 `DrawImage(SkiaEffect, Vector2)` 两个重载（阴影按偏移绘制）。
- `CanvasDevice` 实现 `Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice`（Win2D 的 `CanvasDevice` 在 Windows 上就是这个接口的实现者，`Trim()` 在 Skia 侧是空实现）。截图链路里 16 行“参数无法从 CanvasDevice 转 IDirect3DDevice”由此消失——**编译通了不等于能截屏**，运行期仍走 portal（P6）。
- `UpstreamSpike.props` 的 `<Page>` 真正去掉了 `Features\Widget\**` 排除项（上一轮改的字符串没匹配上，排除项还在；本轮用计数确认 `removed 1` 后才生效），Widget 的 XAML 由此参与编译。
- 结论仍成立：编译面在收敛，但 `Screenshot` 一族（约 42 行）即便编译通过也需要运行期的 portal 替代，属 P6 口径。

**第 13 轮（2026-12-08 03:38，本机实测：196 → 178）**

- WinRT 的 `As<T>()` COM 投射在 Linux 没有实现：新增 `src/Starward.LinuxApp/Compat/WinRtCastExtensions.cs`（命名空间 `WinRT`，csproj 里 `<Using Include="WinRT" />`），能转就转、转不了抛 `NotSupportedException` 并说明 Linux 走 SkiaSharp 读像素。**这是平台缝隙，不是替代实现**：上游的 `IMemoryBufferByteAccess` 路径在 Linux 上根本没有 COM 后端，验收时按“平台缺失”登记，替代路径是 SkiaSharp 位图直读。
- **P17**：`CommunityToolkit.WinUI.Extensions` 的 `AttachedShadowBase` 同样从 `System.Object` 起家（WinUI 里是 `DependencyObject`），导致 `AttachedDropShadow` 进不了 XAML 生成器的 `DependencyObject` 位置。`tools/ilpatch --rebase-type <dll> <types> <extraSearchDir>` 新增通用重挂模式（并按 NuGet 缓存与构建输出补搜索路径，否则 Cecil 写不出去：`Failed to resolve assembly: 'Uno.UI.Dispatching'`），`tools/patch-toolkit-shadow.sh` 原地打补丁并留 `.upstream`。
- 教训：Cecil 改写需要能解析被引用程序集；`Uno.UI.Dispatching.dll` 不在 `uno.winui` 包里，只在构建输出目录与 hotdesign 工具目录里，所以重挂脚本必须把 `src/Starward.LinuxApp/bin/Debug/net11.0-desktop` 传给解析器。

**第 14 轮（2026-12-08 03:42，本机实测：178 → 148，全量测试 396 通过）**

- HLSL 向量语义补齐（`src/Starward.LinuxApp/Drawing/ComputeSharpShim.cs`）：`float2`/`float3`/`float4` 现在支持标量在左、在右的 `+ - * /`，向量间 `+ - * /`，以及一元取负 —— 上游着色器的算式原来是按 HLSL 写的，C# 侧只给了乘法。
- `CanvasTextFormat` 的 `FontStretch` 改成 `Windows.UI.Text.FontStretch`、`WordWrapping` 改成 `CanvasWordWrapping`（原来我图省事用了 `int`/`bool`，与 Win2D 的类型不符，上游赋值处直接 CS0266/CS0029）。
- `CanvasTextLayout` **真正实现了换行**：按宽度贪心断行（拉丁文优先在空格后断，CJK 无空格时按字符断），`DrawBoundsWidth` 取最长行、`ayoutBoundsIncludingTrailingWhitespace` 与 `LineMetrics` 都按实际行数给出，`Draw` 逐行按 `LineSpacing`/`LineSpacingBaseline` 落基线。此前它只测单行——编译能过但渲染是错的，这类“表面完整、行为缺失”的垫片要单独登记。

**第 15–16 轮（2026-12-08 04:17，本机实测：148 → 32）**

- `PixelShaderEffect<T>` 的形状纠正：Win2D 的 `PixelShaderEffect` **不带泛型**，泛型的那个只在 `ComputeSharp.D2D1.WinUI`。原来我在两个命名空间都放了泛型版，上游文件同时 `using` 两者就 CS0104。实现改为 `Microsoft.Graphics.Canvas.Effects.SkiaPixelShaderEffect<T>`（抽象基类），ComputeSharp 侧继承。
- `CanvasGeometry : ICanvasImage`（Win2D 里几何体能当图层裁剪源），工厂方法补上 `device` 首参重载；`ICanvasImage` 现在继承 `IGraphicsEffectSource`（Win2D 的形状）。
- 文本枚举从 `Microsoft.Graphics.Canvas` 挪到 `Microsoft.Graphics.Canvas.Text`（`CanvasWordWrapping`、`CanvasLineSpacingMode`、`CanvasDrawTextOptions`），`CanvasLineSpacingMode.FontSize` 更正为 Win2D 的 `Uniform`。
- 新增 Win2D 效果：`CropEffect`、`ScaleEffect`、`GammaTransferEffect`（含 `RedDisable`/`GreenDisable`/`BlueDisable`/`AlphaDisable`），`HistogramEffect` 补 `NumBins`/`ChannelSelect`，`ColorMatrixEffect` 补 `ClampOutput`。
- `CanvasBitmap`/`CanvasRenderTarget` 实现 `IDirect3DSurface`（Win2D 的位图就是 surface），`CanvasImageSource` 继承 `Microsoft.UI.Xaml.Media.ImageSource`。
- 依赖缺口补丁（fork `~/projects/github/uno`）：`GraphicsCaptureItem` 补 `As<T>()` 两种形态与 `TryCreateFromWindowId(Windows.UI.WindowId)` 重载（全部 `[Uno.NotImplemented]` 桩），`Windows.Graphics.DisplayId` 补 `(ulong)` 构造。**这些是编译面形状，运行期截图仍走 portal（P6）**。
- `WinRT.MarshalInspectable<T>` 垫片：`FromManaged` 在 Linux 抛 `NotSupportedException`（没有 widget host 可交付 inspectable），不返回伪造句柄。
- 教训：`GlobalUsings` 里 `<Using Include="ComputeSharp" />` 是上游 Windows 构建由包 props 提供的，shim 必须同样注入；`float3` 之类在 `ImageSaver` 里无 `using` 也能编译就是这个原因。

**第 17 轮（2026-12-08 04:31，本机实测：`EnableUpstreamSpike=true` 编译 **0 错误**）**

上游应用层全部纳入编译：274 个 `.cs` + 88 个 `.xaml`（23 个功能目录 + 4 个基类），此前 846 行错误已清零。本表的「纳入编译」列由此整体翻面。

这一档只证明**编译通过**，不证明能运行：以下三类在运行期仍需平台实现，均已在 `patches.md` / `status.md` 登记——

- 截图与 HDR 亮度采样（`ScreenCaptureService`、`GenshinHDRLuminanceSettingDialog`）编译走了 `IDirect3DSurface` 形状，运行期由 `org.freedesktop.portal.Screenshot` 承担（P6）。
- 托盘窗口（`Features/ViewHost/SystemTrayWindow.xaml.cs`）要 `System.Drawing.Icon` + Vanara 的 `LoadIcon`，Linux 侧由 `src/Starward.Linux/Tray/StatusNotifierItemHost.cs` 承担。
- 小组件宿主（`Features/Widget/**`）实现的是 `Microsoft.Windows.Widgets.Providers` 接口，Linux 没有宿主进程，`WidgetManager.GetWidgetInfos()` 恒空。

本轮同时暴露并修掉两个依赖侧缺陷（都已进 fork）：

- **P18**：x:Bind 解析器不接受负数字面量（`ElementWeaknessVisibility(x, -1)`），报 `Invalid identifier character -`。修 `XBindExpressionParser.CoreParser.cs` 的 `ParseXBindArgument`。
- **生成器投放**：`Uno.UI.SourceGenerators.dll` 以 analyzer 形式随 `uno.winui` 包发布，不在 `Uno.UI.dll` 里；`tools/build-uno-fork.sh --package` 现在一并构建并投放它（原件留 `.upstream`），否则改了生成器源码也不生效。
