"""Run the original frame-1 geometry and walking checks before any temporary weather test."""
import sys,time,runpy
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
mode=sys.argv[-1]
print('default',S.get('HV_Flora_LOD_Mode'),flush=True)
if mode!='B':assert S['HV_Flora_LOD_Mode']==1
setmode(mode)
for file in ['measure44.py','route44.py','safety44.py']:
 log('start',mode,file)
 runpy.run_path(str(Path(__file__).resolve().parent/file),run_name='__main__')
 trim()
