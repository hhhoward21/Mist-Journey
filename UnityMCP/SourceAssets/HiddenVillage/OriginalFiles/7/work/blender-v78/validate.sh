#!/bin/bash
set -euo pipefail
export OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 MALLOC_ARENA_MAX=2
P="$PWD/E/work/blender-v78";T="$PWD/test";L="$PWD/E/Hidden_Village_Scene_Light.blend"
B=(blender -t 7 -b --factory-startup --disable-autoexec --python-exit-code 1)
for mode in A F;do
 "${B[@]}" -P "$P/post.py" -- "$L" "$mode" > "$T/post$mode.log" 2>&1
done
for mode in A F;do
 "${B[@]}" "$L" -P "$P/views.py" -- "$mode" 6,7,1,2,3,4,5 > "$T/render$mode.log" 2>&1
done
