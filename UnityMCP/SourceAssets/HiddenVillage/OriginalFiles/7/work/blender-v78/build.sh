#!/bin/bash
set -euo pipefail
export OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 MALLOC_ARENA_MAX=2
P=$(cd "$(dirname "$0")" && pwd)
T="$PWD/test";K="$PWD/base/Hidden_Village_Scene_Light.blend";L="$PWD/E/Hidden_Village_Scene_Light.blend"
if [ -e "$T" ] || [ -e "$PWD/base" ] || [ -e "$PWD/E" ];then echo "Use a clean working directory." >&2;exit 1;fi
python3 "$P/inputs.py"
cp -r "$P/." "$PWD/E/work/blender-v78/"
P="$PWD/E/work/blender-v78"
B=(blender -t 7 -b --factory-startup --disable-autoexec --python-exit-code 1)
"${B[@]}" "$K" -P "$P/inspect44e.py" > "$T/inspection.log" 2>&1
"${B[@]}" "$K" -P "$P/regression.py" -- "$T" B > "$T/checkB.log" 2>&1
"${B[@]}" -P "$P/survey.py" -- "$K" B > "$T/surveyB.log" 2>&1
python3 "$P/crowns.py" > "$T/crowns.log"
"${B[@]}" "$K" -P "$P/bank.py" > "$T/bank.log" 2>&1
"${B[@]}" "$K" -P "$P/wire.py" -- "$T" Pre > "$T/wire.log" 2>&1
"${B[@]}" "$L" -P "$P/retain.py" > "$T/retained.log" 2>&1
"${B[@]}" -P "$P/extent.py" > "$T/extent.log" 2>&1
bash "$P/validate.sh"
python3 "$P/audit.py"
python3 "$P/package.py"
