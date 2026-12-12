#!/usr/bin/env bash
# 负责：生成"裸名"编解码库软链目录，供 Starward.Codec 里那两处 NativeLibrary.Load("jxl_threads") 命中。
# AUR 包不跑这个脚本：packaging/aur/starward-launcher.sh 在每次启动时生成同样的目录。
# 不负责：DllImport 名（jxl/avif/lcms2/uhdr）——那些由 src/Starward.Linux/Codec/CodecNativeLibraries.cs 解析。
# 何时更新：发行版换了 soname，或 Codec 里新增了走 NativeLibrary.Load 的库。
set -euo pipefail

repo_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out_dir="${1:-$repo_dir/build/codec-shims}"

# DllImport 名 → 候选 soname（与 CodecNativeLibraries.cs 保持同一份清单）。
declare -A candidates=(
  [jxl]="libjxl.so.0.13 libjxl.so.0"
  [jxl_threads]="libjxl_threads.so.0.13 libjxl_threads.so.0"
  [jxl_cms]="libjxl_cms.so.0.13 libjxl_cms.so.0"
  [avif]="libavif.so.16 libavif.so.0"
  [lcms2]="liblcms2.so.2 liblcms2.so.0"
)

mkdir -p "$out_dir"

for name in "${!candidates[@]}"; do
  target=""
  for soname in ${candidates[$name]}; do
    if resolved=$(ldconfig -p | awk -v n="$soname" '$1 == n { print $NF; exit }') && [ -n "$resolved" ]; then
      target="$resolved"
      break
    fi
  done
  if [ -z "$target" ]; then
    rm -f "$out_dir/$name"
    echo "跳过 $name：系统未安装对应库" >&2
    continue
  fi
  ln -sfn "$target" "$out_dir/$name"
  echo "$name -> $target"
done

echo
echo "用法：LD_LIBRARY_PATH=$out_dir ./src/Starward/bin/Debug/net11.0-desktop/Starward"
echo "测试：LD_LIBRARY_PATH=$out_dir dotnet test tests/Starward.Tests/Starward.Tests.csproj"
