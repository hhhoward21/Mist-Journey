#!/usr/bin/env bash
set -euo pipefail
# Start with a clean staging root, 5 source ZIPs in Review/, both E2 script sets in out/.
export OMP_NUM_THREADS=1 OPENBLAS_NUM_THREADS=1 MALLOC_ARENA_MAX=2 PYTHONDONTWRITEBYTECODE=1
W=out/scripts
for d in tmp src out/E1 out/E2 out/Validation; do
 if [ -e "$d" ];then echo "Use a new root with no $d. Inputs will not be overwritten." >&2;exit 1;fi
done
python "$W/prepare.py"
for p in capture reduce;do
 blender -b -t 7 --factory-startup --disable-autoexec --python-exit-code 1 "$PWD/src/Hidden_Village_Scene_Light.blend" -P "$W/$p.py"
done
for p in slots models world instances geometry_check collision foot_check index metadata deps package;do
 python "$W/$p.py"
done
mkdir -p tmp/test
for p in "$PWD"/Review/*.zip "$PWD"/out/*.zip;do ln -s "$p" tmp/test/;done
python out/assemble_unity_bundle.py --input tmp/test --out tmp/stage2
python "$W/report.py"
python "$W/package.py"
