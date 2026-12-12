using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Starward.Linux.Codec;

/// <summary>
/// 负责：把 `Starward.Codec` 的裸名 DllImport（`jxl`、`jxl_threads`、`jxl_cms`、`avif`、`lcms2`、`uhdr`）
/// 解析到 Linux 的系统库。
/// 不负责：Windows 侧（NuGet 包自带原生库，按 .dll 直接命中）；也不负责 VP9（走 Windows Media Foundation，Linux 无对应实现）。
/// 何时更新：新增编解码库、发行版换了 soname、或 libultrahdr 进入仓库后要加映射。
/// </summary>
/// <remarks>
/// 这套映射存在的原因是程序集的目标框架：`Starward.Codec` 只发布 `net10.0-windows7.0`，.NET 于是按 Windows 的
/// 规则做 DllImport 探测（`jxl_threads` → `jxl_threads.dll`），不会自己尝试 `libjxl_threads.so`。
/// 系统里有的只是带前缀与后缀的 Unix 名字，因此必须由这里补上。
/// </remarks>
public static class CodecNativeLibraries
{
    /// <summary>DllImport 名 → 候选 soname，按顺序取第一个能加载的。</summary>
    private static readonly Dictionary<string, string[]> Candidates = new(StringComparer.Ordinal)
    {
        ["jxl"] = ["libjxl.so.0.13", "libjxl.so.0"],
        ["jxl_threads"] = ["libjxl_threads.so.0.13", "libjxl_threads.so.0"],
        ["jxl_cms"] = ["libjxl_cms.so.0.13", "libjxl_cms.so.0"],
        ["avif"] = ["libavif.so.16", "libavif.so.0"],
        ["lcms2"] = ["liblcms2.so.2", "liblcms2.so.0"],
        // Arch 的 libultrahdr 在 extra 仓库；没装时这里保持缺席，调用方按 DllNotFoundException 降级成 SDR。
        ["uhdr"] = ["libultrahdr.so.0", "libultrahdr.so"],
    };


    /// <summary>
    /// 为已加载的 `Starward.Codec` 程序集安装解析器；程序集不在时什么也不做，重复调用直接返回。
    /// 必须在第一次用到 Codec 类型之前调用（`Program.Main` 与测试夹具都这么做）。
    /// </summary>
    public static void Register()
    {
        Assembly? codec = Type.GetType("Starward.Codec.AVIF.avifDecoderLite, Starward.Codec", throwOnError: false)?.Assembly;
        if (codec is null)
        {
            return;
        }
        try
        {
            NativeLibrary.SetDllImportResolver(codec, Resolve);
        }
        catch (InvalidOperationException)
        {
            // 已经装过了，保留先装的那个。
        }
    }


    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!Candidates.TryGetValue(libraryName, out string[]? names))
        {
            return IntPtr.Zero;
        }
        foreach (string name in names)
        {
            if (NativeLibrary.TryLoad(name, out nint handle))
            {
                return handle;
            }
        }
        // 落到默认探测，让它把 DllNotFoundException 抛给调用方。
        return IntPtr.Zero;
    }
}
