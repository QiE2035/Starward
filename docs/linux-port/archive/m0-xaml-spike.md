# M0 XAML 编译闸门实验记录

> **历史快照（截至 2026-12-03）· 已过时，不作为实施/验收依据；现行文档见 [../README.md](../README.md)。**
>
> 本文保留当时实验过程与结论，未按现行结论改写；“下一步/建议/临时改动”等均为当时记录，不代表当前仓库状态。

日期：2026-12-03
分支：`feat/linux-uno`

## 目的

验证已批准方案的核心假设：**在不依赖 Windows 的前提下，Uno 7 的 XAML 编译器能处理 Starward 的真实 XAML**，从而把"逐页迁移"限定为常规工作量，而不是不可逾越的障碍。

## 方法

在分支上临时把 `src/Starward/Starward.csproj` 改为：

- `Sdk="Uno.Sdk/7.0.22"`
- `TargetFramework=net11.0-desktop`
- `UnoFeatures=Skia;Toolkit;Mvvm;MediaPlayerElement`
- 移除 Windows 独占包（WindowsAppSDK、CsWinRT、Win2D、ComputeSharp、H.NotifyIcon、H.InputSimulator、Scighost.WinUI、Vanara.*、Starward.Codec/GameInput/Win2D）
- 暂时去掉 `Starward.GameInstall` 项目引用（其 TFM 为 `net11.0-windows7.0`，NuGet 报 `NU1201`）
- 执行 `dotnet build -f net11.0-desktop`

实验后已用 `git checkout -- src/Starward/Starward.csproj` 还原，避免在闸门未通过前破坏 Windows 构建。

## 结果

**Uno 的 XAML 编译器在 Linux 上正常执行**（没有出现 WinUI 的 `XamlCompiler output file ... was not created` 崩溃），并给出可定位的具体错误：

1. `UXAML0001: Unable to resolve ImageEx` / `The type {using:Scighost.WinUI.ImageEx}ImageEx could not be found`
   影响 `AppBackground.xaml`、`AppBackgroundImageExStyle.xaml` 及所有继承其样式的页面；代码侧只有 `src/Starward/Controls/CachedImage.cs` 与 `src/Starward/Features/Screenshot/ImageViewWindow.xaml.cs` 使用 `Scighost.WinUI.ImageEx`。
2. `UXAML0001: The type '{using:CommunityToolkit.WinUI.Controls}WrapPanel' could not be found`（ApocalypticShadowPage.xaml:308）
   → 需要 `CommunityToolkit.WinUI.Controls.Primitives` 的 Uno 可用版本或本地 WrapPanel。
3. `Property 'CommunityToolkit.WinUI.VisualExtensions.NormalizedCenterPoint' is not available`、`UIElementExtensions.ClipToBounds is not available`（BackgroundViewPage.xaml:160/163）
   → 需要 Uno 兼容的附加属性实现或改用等价设置。
4. `The type {using:Microsoft.Xaml.Interactivity}Interaction could not be found`
   → 需要 `Microsoft.Xaml.Behaviors.WinUI.Managed`（或 Uno 兼容替代）。
5. `AppBackgroundImageExStyle.xaml` 的 Style 在 ImageEx 缺失时无法解析 `Background`/`Foreground`/`IsTabStop`/`Template` 等属性（属 1 的连带错误）。

## 结论

- 闸门的核心不确定性已排除：**XAML 编译在 Linux 上可行**，迁移是"控制/附加属性/行为"的逐项替换，不是工具链死路。
- 下一步最小修复集：
  1. 用 `Starward.Compat.ImageEx` 替换 `Scighost.WinUI.ImageEx`（需覆盖 `Source`/`Stretch`/`CornerRadius`/`Background` 等实际使用面）。
  2. 引入或内联 `WrapPanel`、`VisualExtensions.NormalizedCenterPoint`、`UIElementExtensions.ClipToBounds`。
  3. 引入行为库或替换 `Interaction` 用法。
  4. `Starward.GameInstall` 改为 `net11.0` + 平台条件编译，解除 `NU1201`。
- 完成上述最小集后，重新跑闸门，目标是先让 `GameLauncherPage`/`SettingPage`/`GachaLogPage` 三页通过编译。

## 复现

临时改动要点（实验态，不是当前仓库状态）：

```xml
<Project Sdk="Uno.Sdk/7.0.22">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0-desktop</TargetFramework>
    <UnoFeatures>Skia;Toolkit;Mvvm;MediaPlayerElement</UnoFeatures>
    <DefineConstants>DISABLE_XAML_GENERATED_MAIN</DefineConstants>
  </PropertyGroup>
</Project>
```

构建命令：

```bash
dotnet build src/Starward/Starward.csproj -c Debug -f net11.0-desktop
```

## 后续进展（同日）

- 已实现 `src/Starward.Compat/ImageEx/ImageEx.cs`：沿用 `Scighost.WinUI.ImageEx` 命名空间与控制面（`Source`/`PlaceholderSource`/`Stretch`/`PlaceholderStretch`/`NineGrid`/`CornerRadius`、`ImageExOpened`/`ImageExFailed`、`ProvideCachedResourceAsync`），并带 `Themes/Generic.xaml` 默认模板；`dotnet build src/Starward.Compat` 通过。
- `CommunityToolkit.WinUI.Controls.Primitives` / `.Helpers` / `.Behaviors` / `.Animations` 8.2.251219 均含 **`lib/net9.0/` 平台中立程序集**（同一包还有 `net9.0-windows10.0.x` 等）；Uno 转换时应保留这些包并让 NuGet 选中 `net9.0`，而不是删除后自行重写 `WrapPanel`/`VisualExtensions`。
- `Image.NineGrid` 在 Uno 中未实现（`Uno0001`），模板里不再绑定它；控件仍保留该属性以兼容 XAML。

## 第二轮转换探测（保留 CommunityToolkit `net9.0` + `Starward.Compat`）

在上一轮基础上保留 `CommunityToolkit.WinUI.*` 包、引用 `Starward.Compat`，仍暂时去掉 `Starward.GameInstall`。错误从"控制/行为缺失"变成"Windows API 与独占功能缺失"，按类别统计（去重前）：

| 类别 | 代表错误 | 处理方向 |
| --- | --- | --- |
| Win2D / ComputeSharp | `CanvasBitmap` 76、`CanvasDevice` 62、`CanvasEffectGraph` 20、`ID2D1PixelShader` 12、`D2DInput*` 系列 | 引用 `Uno.WinUI.Graphics2DSK`；effect/shader 文件排除或改写 |
| Vanara P/Invoke | `Vanara` 68、`HWND` 12、`Kernel32` 8、`User32` 30、`Win32Error` 8 | 平台层用 libc P/Invoke 重写，或在页面层排除 |
| 已移除项目引用 | `Starward.GameInstall` 72、`Starward.Codec` 60、`GameInstallProgressDTO` 等 | `GameInstall` 改 `net11.0`；Codec 功能排除到 M5 |
| GameInput / 手柄 | `GameInputGamepadButtons` 16、`GameInputGamepadState` 8、`VirtualKeyCode` 14 | M4/M6 再迁移，先排除 |
| UXAML | `CanvasSwapChainPanel`、`Invalid identifier character` 20 | 页面排除/改写；XAML 命名需避开 Uno 保留字 |

结论：整体转换不能"一次性全绿"，必须像常规 Linux 移植那样先排除未迁移功能（截图捕获、Codec、Overlay、Widget、手柄、Win2D 背景/图表），让外壳与三条主流程先跑起来，再按里程碑恢复。**建议的第一批 `<Page Remove>` / `<Compile Remove>`**：`Features/Codec/**`、`Features/Screenshot`（捕获与转码部分）、`Features/Widget/**`、`Features/GamepadControl/**`、`Features/Overlay/**`、`Features/Background/AppBackground*`、`Studio/`、`Update/UpdateWindow` 以及使用 `CanvasSwapChainPanel` 的页面。

> ⚠️ **边界（2026-12-06 补）**：上述排除只是 **M0 的构建策略**，用于先让外壳编译通过；交付验收按 `AGENTS.md` 的"功能面全量通过"执行，排除项必须逐条恢复，不能当作"先上线"的依据。

## 第三轮：真实页面在 Uno 下编译（2026-12-03）

新增 `src/Starward.XamlProbe`（Uno.Sdk 7.0.22 / net11.0-desktop / Library），以 `Link` 方式直接编译仓库里的**原始 XAML 与 code-behind**（不复制、不改动上游文件）：

| 文件 | 行数 | 结果 |
|---|---|---|
| `src/Starward/Features/Setting/SettingPage.xaml` | 108 | 编译通过 |
| `src/Starward/Features/Setting/AboutSetting.xaml` | 170 | 编译通过 |
| `src/Starward/Features/ViewHost/BlankPage.xaml` | 20 | 编译通过 |
| `src/Starward/Features/ViewHost/MainWindowCloseDialog.xaml` | 30 | 编译通过 |

覆盖到的 Uno 能力：`PageBase` 继承、`NavigationView` 完整用法（`PaneHeader`/`MenuItems`/`ItemInvoked`/自定义 Resources）、`Frame.Navigate(typeof)`、`x:DefaultBindMode`、静态 `x:Bind`（`Lang.*`、`AppConfig.AppVersion`）、`IAsyncRelayCommand.IsRunning`、`ContentDialog` + `RadioButtons`、`EnumItemsSource<T>` 生成器、`FontIcon` 的 `ThemeResource` 字体、`Starward.Assets` 内容包。

为隔离依赖，探针内提供了最小桩（`Stubs.cs`）：

- `AppConfig`：`GetLogger<T>`、`AppVersion`、`EnablePreviewRelease`、`GetService<T>`；
- 9 个设置子页面的空类（`SettingPage` 只做 `typeof()` 导航）；
- `UpdateService.GetLatestVersionAsync`、`UpdateWindow.NewVersion`。

**结论**：XAML 层对 Uno 7 没有结构性障碍；剩余工作是逐页补齐真实服务与 Windows API 替代，而不是改 XAML 写法。下一批目标：`GameLauncherPage`、`GachaLogPage`（依赖 GameInstall/Gacha 服务，需要先移植服务层）。
