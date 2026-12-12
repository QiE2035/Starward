using System.Reflection;
using System.Runtime.InteropServices;
using Starward.Codec.AVIF;
using Starward.Codec.JpegXL.Decode;
using Xunit;

namespace Starward.Tests.Codec;

/// <summary>
/// 负责：证明 `Starward.Codec` 用的是官方 0.5.2 程序集，且它在 Linux 上能通过系统编解码库真正解码。
/// 不负责：上游截图/图片页的界面表现（那属于功能面验收），也不覆盖 VP9（Windows Media Foundation 专属）。
/// 何时更新：换 Codec 包版本、换系统库、或 libultrahdr 装进发行版后。
/// </summary>
public class CodecPortTests
{
    static CodecPortTests()
    {
        // 与产品同样的注册顺序：先装 DllImport 解析器，再用 Codec 类型。
        Starward.Linux.Codec.CodecNativeLibraries.Register();
    }


    private static string Fixture(string name)
        => Path.Combine(AppContext.BaseDirectory, "fixtures", "codec", name);


    [Fact]
    public void The_referenced_assembly_is_the_published_build()
    {
        Assembly assembly = typeof(avifDecoderLite).Assembly;

        Assert.Equal("Starward.Codec", assembly.GetName().Name);
        Assert.Equal(new Version(0, 5, 2, 0), assembly.GetName().Version);
    }


    [Theory]
    [InlineData("libjxl.so")]
    [InlineData("libjxl_threads.so")]
    [InlineData("libjxl_cms.so")]
    [InlineData("libavif.so")]
    [InlineData("liblcms2.so")]
    public void The_system_codec_libraries_are_present(string library)
    {
        // 原版程序集用裸名 DllImport("jxl") 等；.NET 在 Linux 上把它解析成 lib<name>.so，
        // 因此这些 .so 必须真实存在于系统里，移植侧没有自带任何 Windows 原生库。
        Assert.True(NativeLibrary.TryLoad(library, out nint handle), $"{library} 未找到");
        NativeLibrary.Free(handle);
    }


    [Fact]
    public void The_jpeg_xl_decoder_decodes_a_real_file_when_the_parallel_runner_is_reachable()
    {
        byte[] bytes = File.ReadAllBytes(Fixture("sample.jxl"));

        // Codec 取并行 runner 用的是 NativeLibrary.Load("jxl_threads")，不是 DllImport，
        // 所以 DllImport 解析器帮不上忙；shell 里必须把 tools/codec-shims.sh 生成的
        // 裸名软链目录放进 LD_LIBRARY_PATH（AUR 包由启动脚本负责）。
        bool runner = NativeLibrary.TryLoad("jxl_threads", out nint runnerHandle);
        if (runner)
        {
            NativeLibrary.Free(runnerHandle);
            using JxlDecoderLite decoder = JxlDecoderLite.Create(bytes);
            Assert.Equal(2048u, decoder.Width);
            Assert.Equal(1152u, decoder.Height);
            Assert.NotEmpty(decoder.GetPixelBytes());
            return;
        }

        // 没有软链目录时必须是可捕获的 DllNotFoundException，而不是进程崩溃。
        DllNotFoundException error = Assert.ThrowsAny<DllNotFoundException>(() => JxlDecoderLite.Create(bytes));
        Assert.Contains("jxl_threads", error.Message);
    }


    [Fact]
    public void The_avif_decoder_decodes_a_real_file()
    {
        byte[] bytes = File.ReadAllBytes(Fixture("sample.avif"));

        using avifDecoderLite decoder = avifDecoderLite.Create(bytes);

        Assert.Equal(2048u, decoder.Width);
        Assert.Equal(1152u, decoder.Height);
    }


    [Fact]
    public void UltraHdr_reports_absence_without_touching_the_native_library()
    {
        // 不能在这里构造 UhdrEncoder 探它：库缺失时半构造对象会在终结器线程再碰一次原生库，
        // 异常没人接，直接把测试宿主带走（实测每次全套跑都 abort）。能力查询必须是纯托管判断。
        bool installed = NativeLibrary.TryLoad("libultrahdr.so.0", out nint handle)
                      || NativeLibrary.TryLoad("libultrahdr.so", out handle);
        if (installed)
        {
            NativeLibrary.Free(handle);
        }

        Assert.Equal(installed, Starward.Linux.Codec.UltraHdrSupport.IsAvailable);
    }
}
