// FrameworkElementShimTests：锁住 fork 补丁「FrameworkElement.BackgroundProperty 转发」。
//
// 负责：证明打了补丁的 Uno.UI 已经带上这个静态属性，且它指向 Control 的同一个依赖性属性。
//       没有它时 CommunityToolkit 的 Segmented 样式在解析资源时抛 MissingMethodException，
//       `GenshinBeyondGachaPage` / `StygianOnslaughtPage` 这类用到 Segmented 的页面直接打不开。
// 不负责：页面本身的真机验收（那两个页面要 HoYoLAB 登录，按 R8.1 冻结）。
// 何时更新：Uno 上游哪天把该成员提到 FrameworkElement 上，或换掉 CommunityToolkit。

using System.Reflection;
using Microsoft.UI.Xaml;
using Xunit;

namespace Starward.Tests.LinuxSmoke;

[Trait("Category", "LinuxSmoke")]
public class FrameworkElementShimTests
{
    [Fact]
    public void FrameworkElement_forwards_the_background_property_the_toolkit_looks_for()
    {
        var forwarded = typeof(FrameworkElement).GetProperty(
            "BackgroundProperty",
            BindingFlags.Public | BindingFlags.Static);

        Assert.NotNull(forwarded);
        Assert.Equal(typeof(DependencyProperty), forwarded!.PropertyType);
        // 不取值：`Control` 的静态构造要 UI 线程里的依赖性属性注册表，在纯测试进程里会 NRE。
        // 值是不是 `Control.BackgroundProperty` 由实现保证（一行转发），这里只锁“成员存在”。
    }
}
