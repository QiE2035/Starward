#!/usr/bin/env bash
# 负责：按 forks.lock.json 把 fork 产出的 NuGet 包同步到仓库内 artifacts/forks-feed 并校验 sha256；
#       开发期可以从本地 fork 工作树重新构建同一个 feed（build-local）。
# 不负责：构建 Starward、包源映射（见 nuget.config）、在 fork 仓库发布 Github Release。
# 何时更新：forks.lock.json 结构、feed 位置或 fork 构建脚本入口变化时。
#
# 用法：
#   tools/forks.sh sync [--force]   下载 lock 中的 .nupkg 到 artifacts/forks-feed 并校验
#   tools/forks.sh verify           校验 artifacts/forks-feed 与 lock 一致
#   tools/forks.sh build-local      从本地 fork 工作树构建同一 feed（要求 HEAD 与 lock 的 commit 一致）
#   tools/forks.sh clean            删除 artifacts/forks-feed
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOCK="${FORKS_LOCK:-$ROOT/forks.lock.json}"
FEED="${FORKS_FEED:-$ROOT/artifacts/forks-feed}"

die() { echo "forks: $*" >&2; exit 1; }

# 输出：fork \t asset \t url \t sha256
lock_records() {
    python3 - "$LOCK" <<'PY'
import json, sys
with open(sys.argv[1], encoding='utf-8') as f:
    lock = json.load(f)
for name, fork in lock['forks'].items():
    release = fork['release'].rstrip('/')
    for asset, sha in fork['packages'].items():
        print(f"{name}\t{asset}\t{release}/{asset}\t{sha}")
PY
}

# 输出：fork \t commit \t repository
lock_forks() {
    python3 - "$LOCK" <<'PY'
import json, sys
with open(sys.argv[1], encoding='utf-8') as f:
    lock = json.load(f)
for name, fork in lock['forks'].items():
    print(f"{name}\t{fork['commit']}\t{fork['repository']}")
PY
}

sha_of() { sha256sum "$1" | cut -d' ' -f1; }

cmd_sync() {
    local force=0
    [ "${1:-}" = "--force" ] && force=1
    mkdir -p "$FEED"
    while IFS=$'\t' read -r _fork asset url sha; do
        local dst="$FEED/$asset"
        if [ "$force" -eq 0 ] && [ -f "$dst" ] && [ "$(sha_of "$dst")" = "$sha" ]; then
            echo "ok   $asset"
            continue
        fi
        local tmp="$dst.part"
        curl -fsSL --retry 3 -o "$tmp" "$url" || { rm -f "$tmp"; die "download failed: $url"; }
        local got; got="$(sha_of "$tmp")"
        if [ "$got" != "$sha" ]; then
            rm -f "$tmp"
            die "sha256 mismatch for $asset (expected $sha, got $got)"
        fi
        mv "$tmp" "$dst"
        echo "got  $asset"
    done < <(lock_records)
}

cmd_verify() {
    local failed=0
    while IFS=$'\t' read -r _fork asset _url sha; do
        local dst="$FEED/$asset"
        if [ ! -f "$dst" ]; then
            echo "missing $asset" >&2
            failed=1
        elif [ "$(sha_of "$dst")" != "$sha" ]; then
            echo "mismatch $asset" >&2
            failed=1
        fi
    done < <(lock_records)
    [ "$failed" -eq 0 ] || die "verification failed"
    echo "forks feed ok ($FEED)"
}

cmd_build_local() {
    mkdir -p "$FEED"
    while IFS=$'\t' read -r name commit _repo; do
        local dir
        case "$name" in
            uno) dir="${UNO_FORK:-$HOME/projects/github/uno}" ;;
            communitytoolkit) dir="${CTK_FORK:-$HOME/projects/github/Windows}" ;;
            *) die "unknown fork in lock: $name" ;;
        esac
        [ -d "$dir/.git" ] || die "local fork not found: $dir (set UNO_FORK/CTK_FORK)"
        local head; head="$(git -C "$dir" rev-parse HEAD)"
        if [ "$head" != "$commit" ]; then
            die "$dir is at $head, lock expects $commit; check out the locked commit first"
        fi
        local tmp; tmp="$(mktemp -d)"
        bash "$dir/build/linux-packages.sh" "$tmp"
        mv "$tmp"/*.nupkg "$FEED"/
        rm -rf "$tmp"
        echo "built $name -> $FEED"
    done < <(lock_forks)
    echo "note: build-local output is not expected to match the release checksums"
}

cmd_clean() {
    rm -rf "$FEED"
    echo "removed $FEED"
}

case "${1:-}" in
    sync) cmd_sync "${2:-}" ;;
    verify) cmd_verify ;;
    build-local) cmd_build_local ;;
    clean) cmd_clean ;;
    *) echo "usage: tools/forks.sh {sync [--force]|verify|build-local|clean}" >&2; exit 2 ;;
esac
