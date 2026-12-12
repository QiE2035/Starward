// PixelSamplerTests：Skia 采样路径的回归测试。
//
// 负责：证明 `Starward.Linux.Imaging.PixelSampler.TryReadBgra` 能解码上游允许的每种背景图格式，
//       并保证输出一定是紧凑的 BGRA（强调色与自定义背景校验都依赖这一点）。
// 不负责：验证强调色算法本身（那是 AccentColorHelper 的事），也不覆盖视频。
// 何时更新：PixelSampler 增加新格式或改变采样边长的规则时。

using Starward.Linux.Imaging;
using Xunit;

public class PixelSamplerTests
{
    private static string Fixture(string name)
        => Path.Combine(AppContext.BaseDirectory, "fixtures", "image", name);

    [Theory]
    [InlineData("sample.png")]
    [InlineData("sample.jpg")]
    [InlineData("sample.webp")]
    [InlineData("sample.bmp")]
    public void Every_background_picture_format_decodes_to_compact_bgra(string name)
    {
        string path = Fixture(name);

        bool ok = PixelSampler.TryReadBgra(path, out byte[] bgra, out int width, out int height);

        Assert.True(ok, $"{name} should decode");
        Assert.True(width > 0 && height > 0);
        Assert.Equal(width * height * 4, bgra.Length);
    }


    [Fact]
    public void The_sample_is_scaled_down_before_the_colour_is_measured()
    {
        PixelSampler.TryReadBgra(Fixture("sample.png"), out _, out int width, out int height);

        Assert.True(width <= PixelSampler.MaxSampleEdge);
        Assert.True(height <= PixelSampler.MaxSampleEdge);
    }


    [Fact]
    public void A_file_that_is_not_a_picture_is_reported_rather_than_thrown()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "image", "not-an-image.png");
        File.WriteAllText(path, "this is not a png");

        Assert.False(PixelSampler.TryReadBgra(path, out _, out _, out _));

        File.Delete(path);
    }
}
