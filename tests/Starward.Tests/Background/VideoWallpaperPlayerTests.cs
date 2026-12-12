using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Starward.Linux.Video;
using Xunit;
using Xunit.Abstractions;

namespace Starward.Tests.Background;

/// <summary>
/// 负责：证明视频壁纸用 libvlc 解码时能真出帧，且连帧内容在变（否则壁纸和静图没区别）。
/// 不负责：上传到 <c>AppBackground</c> 之后的绘制与可见性（那要真机界面验收）。
/// 何时更新：换解码器（libvlc → 别的）或换帧回调协议时。
/// </summary>
public class VideoWallpaperPlayerTests
{
    private readonly ITestOutputHelper _output;

    public VideoWallpaperPlayerTests(ITestOutputHelper output)
    {
        _output = output;
    }


    /// <summary>libvlc 或样片缺失时跳过，让没有解码环境的机器也能跑完整个套件。</summary>
    /// <remarks>
    /// 样片优先取 <c>STARWARD_VIDEO_SAMPLE</c>，否则用 <c>fixtures/video/sample.webm</c>
    /// （2 秒 320×180 的 VP9，35 KB）。
    /// </remarks>
    private static bool TryGetSample(out string path)
    {
        string configured = Environment.GetEnvironmentVariable("STARWARD_VIDEO_SAMPLE") ?? "";
        if (File.Exists(configured))
        {
            path = configured;
            return true;
        }
        string local = Path.Combine(AppContext.BaseDirectory, "fixtures", "video", "sample.webm");
        if (File.Exists(local))
        {
            path = local;
            return true;
        }
        path = "";
        return false;
    }


    [Fact]
    public async Task Frames_come_out_and_differ()
    {
        if (VideoWallpaperPlayer.TryCreate() is not { } player)
        {
            _output.WriteLine("libvlc 不可用，跳过");
            return;
        }
        using (player)
        {
            if (!TryGetSample(out string sample))
            {
                _output.WriteLine("找不到 .webm 样片，跳过");
                return;
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var sizes = new List<(int Width, int Height)>();
            var hashes = new HashSet<uint>();
            var secondFrame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            player.FrameReady += (bgra, width, height) =>
            {
                sizes.Add((width, height));
                uint hash = 2166136261;
                for (int i = 0; i < bgra.Length; i += 997)
                {
                    hash = (hash ^ bgra[i]) * 16777619;
                }
                hashes.Add(hash);
                if (hashes.Count >= 3)
                {
                    secondFrame.TrySetResult();
                }
            };
            player.Failed += message => secondFrame.TrySetException(new InvalidOperationException(message));
            player.Play(sample);
            await secondFrame.Task.WaitAsync(timeout.Token);
            player.Stop();

            Assert.NotEmpty(sizes);
            Assert.All(sizes, size =>
            {
                Assert.True(size.Width > 0 && size.Height > 0);
                Assert.True(size.Width <= 1280, $"帧宽度应压到 1280 以内，实际 {size.Width}");
            });
            Assert.True(hashes.Count >= 3, $"只收到 {hashes.Count} 种不同的帧，画面不会动");
            _output.WriteLine($"收到 {sizes.Count} 帧，尺寸 {sizes[0].Width}x{sizes[0].Height}，内容哈希 {hashes.Count} 种");
        }
    }
}
