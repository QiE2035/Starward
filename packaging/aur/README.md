# Arch 打包（三种本地变体）

本目录准备 `starward`、`starward-git`、`starward-bin` 三套 PKGBUILD；当前只在仓库内维护并做本地 `makepkg` 验证，**尚未提交 AUR，也未上传 `starward-bin` 的发布资产**。`.SRCINFO` 在真正发布时生成，不入库。

| 目录 | pkgname | 来源 | 用途 |
|---|---|---|---|
| `starward/` | `starward` | 固定提交 `4379d4d682aac32eeb1553ee5e73ae60ae4fb0cf` 的源码归档 | 稳定版源码构建 |
| `starward-git/` | `starward-git` | `feat/linux-uno` 最新提交，`pkgver()` 生成版本 | 跟踪分支 |
| `starward-bin/` | `starward-bin` | GitHub Release `v0.1.0` 的 `starward-0.1.0-linux-x86_64.tar.zst` | 预编译包 |

三者共用 `../starward.desktop` 与 `../starward-launcher.sh`（PKGBUILD 通过 `$startdir/../` 引用；真正提交 AUR 时需复制进各包目录）。运行时依赖全部走系统包，均包含 `mpv`（`libmpv.so.2`）。

## 本地验证

```bash
cd packaging/aur/starward       && makepkg -f
cd packaging/aur/starward-git   && makepkg -f
cd packaging/aur/starward-bin   && makepkg -f
```

`starward` 直接从固定提交归档构建；`starward-git` 从 `feat/linux-uno` 拉取最新提交（需要网络与 `git`）；`starward-bin` 的 `source` 指向未来的 `v0.1.0` Release 资产。本次本地验证使用从同一构建生成的归档（本地 `artifacts/packaging/starward-0.1.0-linux-x86_64.tar.zst`，不入库）放入 `SRCDEST` 后运行 `makepkg`；发布时需把它上传到该 Release，校验和已写入 PKGBUILD。
