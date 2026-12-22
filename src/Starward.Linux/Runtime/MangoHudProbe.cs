using System.Text.Json;

namespace Starward.Linux.Runtime;

/// <summary>
/// 负责：判断宿主是否装了 MangoHud 的 Vulkan 隐式层，供「运行环境」页和启动器决定能否透传 MANGOHUD。
/// 不负责：安装/更新 MangoHud，也不读取用户的 MangoHud.conf。
/// 何时更新：MangoHud 改了层清单路径或库文件名时。
/// </summary>
public static class MangoHudProbe
{
    private static readonly string[] ManifestDirectories =
    [
        "/usr/share/vulkan/implicit_layer.d",
        "/usr/local/share/vulkan/implicit_layer.d",
        "/etc/vulkan/implicit_layer.d",
    ];

    private static readonly string[] FallbackLibraries =
    [
        "/usr/lib/mangohud/libMangoHud.so",
        "/usr/lib/libMangoHud.so",
        "/usr/lib/x86_64-linux-gnu/libMangoHud.so",
    ];


    public static bool IsAvailable()
    {
        foreach (var directory in ManifestDirectories)
        {
            if (!Directory.Exists(directory))
            {
                continue;
            }
            foreach (var manifest in Directory.EnumerateFiles(directory, "MangoHud*.json"))
            {
                if (ManifestPointsToExistingLibrary(manifest))
                {
                    return true;
                }
            }
        }
        return FallbackLibraries.Any(File.Exists);
    }


    private static bool ManifestPointsToExistingLibrary(string manifest)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest));
            if (document.RootElement.TryGetProperty("layer", out var layer)
                && layer.TryGetProperty("library_path", out var library)
                && library.GetString() is { Length: > 0 } path
                && Path.IsPathRooted(path))
            {
                return File.Exists(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (JsonException)
        {
        }
        return false;
    }
}
