#!/usr/bin/env bash
# 负责：Starward 的 AUR 启动入口。生成「裸名」编解码库软链目录（`jxl`/`jxl_threads`/`jxl_cms`/`avif`/`lcms2`），
#       把该目录放进 LD_LIBRARY_PATH 后 exec 真正的可执行文件。
# 为什么需要：`Starward.Codec` 里有两处 `NativeLibrary.Load("jxl_threads")` 直取裸名，不吃 DllImport 解析器
#       （见 docs/linux-port/porting-ledger.md §2.5 与 status.md F62）。
# 不负责：DllImport 名（`jxl`/`avif`/`lcms2`/`uhdr`）的解析——那些由 CodecNativeLibraries.cs 在进程内完成。
# 何时更新：Codec 新增走裸名加载的库，或发行版 soname 变化。
set -euo pipefail

app_dir="${STARWARD_INSTALL_DIR:-/usr/lib/starward}"
shim_dir="${XDG_RUNTIME_DIR:-/tmp}/starward-codec-shims"

declare -A candidates=(
  [jxl]="libjxl.so.0.13 libjxl.so.0"
  [jxl_threads]="libjxl_threads.so.0.13 libjxl_threads.so.0"
  [jxl_cms]="libjxl_cms.so.0.13 libjxl_cms.so.0"
  [avif]="libavif.so.16 libavif.so.0"
  [lcms2]="liblcms2.so.2 liblcms2.so.0"
)

mkdir -p "$shim_dir"

for name in "${!candidates[@]}"; do
  for soname in ${candidates[$name]}; do
    if resolved=$(ldconfig -p | awk -v n="$soname" '$1 == n { print $NF; exit }') && [ -n "$resolved" ]; then
      ln -sfn "$resolved" "$shim_dir/$name"
      break
    fi
  done
done

exec env LD_LIBRARY_PATH="$shim_dir${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" "$app_dir/Starward" "$@"
