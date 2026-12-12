using System;
using System.Runtime.InteropServices;

namespace Starward.Linux.Codec;

/// <summary>
/// 负责：回答「这台机器上能不能用 UltraHDR」——即 Starward.Codec 需要的 libultrahdr 是否可以加载。
/// 不负责：加载别的编解码库（那是 <see cref="CodecNativeLibraries"/> 的事），也不负责 HDR 色调映射本身。
/// 何时更新：发行版开始打包 libultrahdr 后可简化；Codec 换库名时同步 soname。
/// </summary>
/// <remarks>
/// 必须在使用 `UhdrEncoder`/`UhdrDecoder` 之前查这一句。Codec 的 uhdr 构造在库缺失时抛
/// `DllNotFoundException`，而半构造对象在终结器里还会再碰一次原生库，异常落在终结器线程上就没人接，
/// 结果是整个进程结束（不是一次失败的调用）。Arch 的 libultrahdr 在 extra 仓库，默认没装。
/// </remarks>
public static class UltraHdrSupport
{
    private static readonly Lazy<bool> Available = new(() =>
    {
        foreach (string name in (string[])["libultrahdr.so.0", "libultrahdr.so"])
        {
            if (NativeLibrary.TryLoad(name, out nint handle))
            {
                NativeLibrary.Free(handle);
                return true;
            }
        }
        return false;
    });


    /// <summary>libultrahdr 是否可用；结果只探测一次。</summary>
    public static bool IsAvailable => Available.Value;
}
