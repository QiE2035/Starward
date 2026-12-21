// GameBiz → prefix folder name.
//
// Responsible for: giving each new Wine prefix a readable folder name and keeping server variants
//                  on the same prefix as their Chinese client.
// Not responsible for: creating directories (LinuxPathService), registry mapping
//                      (GameRegistryKeys), or migrating legacy folders.
// Update when: a new GameBiz client is added, or GameRegistryKeys changes its folder names.

using Starward.Core;

namespace Starward.Linux.Games;

/// <summary>
/// Readable prefix folder names for new prefixes. The name matches <see cref="Registry.GameRegistryKeys"/>
/// where a registry mapping exists, so registry writes and game launches always use the same folder.
/// </summary>
public static class GamePrefixName
{
    /// <summary>
    /// Returns the prefix folder name for <paramref name="gameBiz"/>. Switchable server variants
    /// (Bilibili, Japanese/Traditional-Chinese Honkai clients) share the folder of their client.
    /// </summary>
    public static string For(GameBiz gameBiz)
    {
        string value = gameBiz.Value;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A known GameBiz is required to name a prefix.", nameof(gameBiz));
        }

        return value switch
        {
            GameBiz.hk4e_cn or GameBiz.hk4e_bilibili => "hk4e_cn",
            GameBiz.hk4e_global => "hk4e_global",
            GameBiz.hkrpg_cn or GameBiz.hkrpg_bilibili => "hkrpg_cn",
            GameBiz.hkrpg_global => "hkrpg_global",
            GameBiz.nap_cn or GameBiz.nap_bilibili => "nap_cn",
            GameBiz.nap_global => "nap_global",
            GameBiz.bh3_cn => "bh3_cn",
            GameBiz.bh3_global => "bh3_global",
            GameBiz.bh3_jp or GameBiz.bh3_asia => "bh3_tw",
            GameBiz.bh3_kr => "bh3_kr",
            GameBiz.bh3_os => "bh3_overseas",
            GameBiz.hyg_cn => "hyg_cn",
            GameBiz.hyg_global => "hyg_global",
            _ => value,
        };
    }
}
