"""Run in new process. Time opening and all seven camera updates before render tests."""
import bpy as b,time,resource,sys,runpy
from pathlib import Path
P=Path(__file__).resolve().parent
task=sys.argv[-1]
runpy.run_path(str(P/'survey.py'),run_name='__main__')
from setup44e import *
S.camera=D.objects[read(T/'B-measure.json')['stats']['camera']]
cam=D.objects['E1 Tea garden survey'];lens=cam.data
D.objects.remove(cam,do_unlink=True);D.cameras.remove(lens)
assert len(S.objects)==2312
S['HV_Flora_LOD_Mode']=1;S.update_tag();update()
sys.argv[-2]=str(T.resolve())
runpy.run_path(str(P/'regression.py'),run_name='__main__')
