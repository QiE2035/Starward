# URL Protocol

Other software or websites can use the `starward` URL protocol to call some features of Starward. This document primarily describes the upstream Windows behavior; see [Linux port status](#linux-port-status) below for the current state in this fork.

![URL Protocol](https://user-images.githubusercontent.com/61003590/278273851-7c614cde-d8c4-403b-876e-cecc3570f684.png)


## Linux port status

- The upstream implementation is [`src/Starward/Features/UrlProtocol/UrlProtocolService.cs`](../src/Starward/Features/UrlProtocol/UrlProtocolService.cs), which writes `HKEY_CURRENT_USER\Software\Classes\Starward` on Windows. Upstream registers the `starward://` handler only when the user enables the corresponding feature in the settings page.
- The Linux platform layer has a freedesktop implementation in [`src/Starward.Linux/Interop/UrlSchemeRegistration.cs`](../src/Starward.Linux/Interop/UrlSchemeRegistration.cs): `UrlSchemeRegistration.Install(executablePath)` writes `$XDG_DATA_HOME/applications/com.starward.linux.desktop` with `MimeType=x-scheme-handler/starward;x-scheme-handler/starward-hyp-login;` and updates `$XDG_CONFIG_HOME/mimeapps.list` under `[Default Applications]`; `Uninstall()` removes them. `UrlProtocolParser` parses `starward://` URLs without UI/process dependencies.
- **The registration logic and its unit tests exist, but they are not wired into the production startup or installation flow.** Current startup (`Program.cs`) does not dispatch `starward://` arguments, and the packaging desktop entry [`packaging/aur/starward.desktop`](../packaging/aur/starward.desktop) does **not** declare `MimeType=x-scheme-handler/...` yet. Treat `starward://` as not active in the packaged Linux app until this is wired.
- Tests: `tests/Starward.Tests/Interop/UrlProtocolParserTests.cs` and `tests/Starward.Tests/Interop/UrlSchemeRegistrationTests.cs`. The `starward-hyp-login://` scheme is related to the frozen login feature.
- The settings-page wording ("registered only when enabled") must not be applied to the Linux port as-is; the Linux entry currently remains unwired as described above.


## Available features

The parameter `game_biz` in the following is a game region identifier and can be viewed in [GameBiz.cs](https://github.com/Scighost/Starward/blob/main/src/Starward.Core/GameBiz.cs). The protocol handler accepts the game identifiers recognized by `GameBiz.TryParse` and mapped by `GameId.FromGameBiz`:

| game_biz (string) | Description                             |
| ----------------- | --------------------------------------- |
| hk4e_cn           | Genshin Impact (Mainland China)         |
| hk4e_global       | Genshin Impact (Global)                 |
| hk4e_bilibili     | Genshin Impact (Bilibili)               |
| hkrpg_cn          | Star Rail (Mainland China)              |
| hkrpg_global      | Star Rail (Global)                      |
| hkrpg_bilibili    | Star Rail (Bilibili)                    |
| bh3_cn            | Honkai 3rd (Mainland China)             |
| bh3_global        | Honkai 3rd (Global)                     |
| nap_cn            | Zenless Zone Zero (Mainland China)      |
| nap_global        | Zenless Zone Zero (Global)              |
| nap_bilibili      | Zenless Zone Zero (Bilibili)            |

Other identifiers present in `GameId` (for example `hyg_cn`, `hyg_global`, `abc_cn`, `abc_global`) are neither accepted by `GameBiz.IsKnown` nor handled by `UrlProtocolService`/`UrlProtocolParser`.


### Start game

```
starward://startgame/{game_biz}?install_path={install_path}
```

**Acceptable query arguments**

|Key|Type|Description|
|---|---|---|
|install_path| `string` (Option) | Folder full path of game executable. |


### Record playtime

```
starward://playtime/{game_biz}?pid={pid}
```

**Acceptable query arguments**

|Key|Type|Description|
|---|---|---|
|pid| `int` (Option) | Game process id. |
