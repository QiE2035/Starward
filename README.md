English | [简体中文](./docs/README.zh-CN.md) | [Tiếng Việt](./docs/README.vi-VN.md) | [日本語](./docs/README.ja-JP.md) | [ภาษาไทย](./docs/README.th-TH.md) | [Русский](./docs/README.ru-RU.md) | [Bahasa Indonesia](./docs/README.id-ID.md)


# Starward

> **Starward** comes from the slogan of Star Rail: May This Journey Lead Us **Starward**, which is very suitable to be used as an app name.

Starward is an open-source third-party launcher developed to address the shortcomings of HoYoPlay (miHoYo Launcher). It supports all PC games of HoYoverse and aims to completely replace the official launcher. In addition to the basic functions of a launcher, it also includes some additional features, such as:

- Record game time
- Switch game accounts
- View game screenshots
- Save gacha records
- Switch game servers

More features are left for you to explore...

The upstream project is [Scighost/Starward](https://github.com/Scighost/Starward) (WinUI 3, Windows). This repository is a **Linux port fork** of it. The translated README files under `docs/` still describe the upstream Windows release; see [Linux port documentation](./docs/linux-port/README.md) for this fork.

## Linux port

This fork ports the upstream application to Linux with **Uno Platform 7 + Skia**. Following route A, the upstream application project `src/Starward/Starward.csproj` is itself the Uno application (`Uno.Sdk`, single target `net11.0-desktop`); there is no separate head project. The platform layer lives in `src/Starward.Linux`, and missing-control compatibility shims live in `src/Starward.Compat`.

- Delivery is Arch AUR only; there are no Windows targets and no in-app self-update (the app only checks the AUR version and points to `pacman -Syu`).
- Login-related features are frozen as-is.
- Status, scope, and known gaps are tracked only in the port documentation — do not infer them from this README:
  - [Linux port documentation index](./docs/linux-port/README.md)
  - [Requirements](./docs/linux-port/requirements.md) · [Status](./docs/linux-port/status.md) · [Porting ledger](./docs/linux-port/porting-ledger.md) · [Acceptance table](./docs/linux-port/acceptance-table.md)
  - [Runtime notes](./docs/linux-port/runtime.md) · [UI spec](./docs/linux-port/ui-spec.md) · [Packaging and patches](./docs/linux-port/patches.md)

## Build and run (Linux)

Prerequisites: .NET SDK **11.0.100** (pinned by `global.json`), `git`, and the system libraries listed in [ThirdParty.md](./docs/ThirdParty.md) and the [packaging files](./packaging/aur/README.md) (GTK3, codec libraries, VLC, etc.; known packaging gaps are tracked in [status.md](./docs/linux-port/status.md)). The first build needs the fork dependency feed:

```bash
tools/forks.sh sync      # fetch fork .nupkg files from GitHub Releases into artifacts/forks-feed
dotnet build Starward.slnx
```

Dependencies are resolved through the repository's `nuget.config` with `globalPackagesFolder=.nuget/packages` and `packageSourceMapping`; forked packages come from the in-repo feed `artifacts/forks-feed`, not from `~/.nuget/packages`. Fork packages are pinned in [forks.lock.json](./forks.lock.json).

The runtime entry point is [`src/Starward/Program.cs`](./src/Starward/Program.cs). For the current local build/run commands and required environment variables, see [`docs/linux-port/status.md` §0](./docs/linux-port/status.md).

## Packaging (Arch AUR)

Arch packaging files are in [`packaging/aur/`](./packaging/aur): three local variants — [`starward`](./packaging/aur/starward/PKGBUILD) (fixed-commit source build), [`starward-git`](./packaging/aur/starward-git/PKGBUILD) (branch build), and [`starward-bin`](./packaging/aur/starward-bin/PKGBUILD) (prebuilt release archive) — plus the shared `starward.desktop` and `starward-launcher.sh`. They are prepared and locally verified with `makepkg`, but not submitted to AUR yet. The PKGBUILDs use system packages for runtime dependencies (including `mpv`) and do not bundle Proton, runners, or components. There is intentionally no checked-in `.SRCINFO`; generate it at release time with `makepkg --printsrcinfo` (it is not committed).

## Dependencies

Forked dependencies are maintained as source forks and consumed from the in-repo feed; the lock file [forks.lock.json](./forks.lock.json) pins repository, branch, commit, and release package hashes. See [ThirdParty.md](./docs/ThirdParty.md) for the dependency inventory and [patches.md](./docs/linux-port/patches.md) for the fork/platform-replacement ledger.

## Documentation

- Linux port documentation entry: [docs/linux-port/README.md](./docs/linux-port/README.md) (authoritative for requirements, status, coverage, acceptance, runtime, UI spec, and patches).
- Upstream behavior references kept in `docs/`: [ThirdParty.md](./docs/ThirdParty.md), [UrlProtocol.md](./docs/UrlProtocol.md), [Localization.md](./docs/Localization.md), [Privacy.md](./docs/Privacy.md). These describe the upstream Windows application unless noted otherwise.

## Localization

Upstream Starward uses [Crowdin](https://crowdin.com/project/starward) for in-app localization. This fork does **not** configure automatic localization sync or a translation workflow; see [Localization Guide](./docs/Localization.md) for the upstream process and how to edit `.resx` files directly in this fork.

## Thanks

Starward is developed by [Scighost](https://github.com/Scighost) and its contributors and translators; this Linux port is based on their work. Upstream thanks [@neon-nyan](https://github.com/neon-nyan) ([Collapse](https://github.com/neon-nyan/Collapse)), [@Lightczx](https://github.com/Lightczx) ([Snap Hutao](https://github.com/DGP-Studio/Snap.Hutao)), Cloudflare for free CDN services and [SignPath Foundation](https://signpath.org/) for free code signing for open-source projects.

<picture>
    <source srcset="https://github.com/Scighost/Starward/assets/61003590/9d369ec3-ab7c-408f-88c2-11bfe4453208" type="image/avif" />
    <img src="https://github.com/Scighost/Starward/assets/61003590/44552992-e2c5-451f-9c2a-73176e8e4e93" width="240px" />
</picture>

And the [third-party libraries](./docs/ThirdParty.md) used in this project.

## License

Starward is distributed under the MIT License. Copyright (c) 2023 Scighost; see [LICENSE](./LICENSE). The Linux port retains the same license.
