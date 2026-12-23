"""Fresh process for each mode. No scene culling, no changes written."""
import bpy as b,sys,time,resource
from pathlib import Path
t=time.monotonic();mode=sys.argv[-1];file=sys.argv[-2]
b.ops.wm.open_mainfile(filepath=str(Path(file).resolve()),load_ui=False,use_scripts=False)
opening=time.monotonic()-t
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
def peak():return resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
plan=read(T/'plan.json');hosts=plan['hosts']
q=dict(openSec=opening,openKiB=peak(),default=S.get('HV_Flora_LOD_Mode'),views=[])
setmode(mode)
maps={y['names'][0]:x for x,y in plan['full'].items()}
tiers={n:i for y in plan['full'].values()for i,n in enumerate(y['names'])}
if mode!='B':
 for y in read(T/'bank.json')['entries'].values():
  for v in y['levels']:tiers[v['name']]=v['level']
triangleTable={}
if mode!='B':
 for name,h in read(T/'wire.json').items():
  triangleTable[name]=[len(D.objects[t].data.loop_triangles) for t in h['variants'][0][1:]]
for j in range(1,8):
 cam=cameraSetup(j,plan);t=time.monotonic();S.camera=cam;dg=update()
 a=dict(camera=cam.name,eye=list(cam.matrix_world.translation),updateSec=time.monotonic()-t,updatePeakKiB=peak())
 log('CAM',mode,j,cam.name,a['eye'],a['updateSec'])
 cache={};raws=[];norms=[];tier=[0,0,0];active=collections.Counter();hcost=collections.Counter();cost=static=0;nums=collections.Counter();others=[]
 for it in dg.object_instances:
  w=it.object
  if w.type!='MESH':
   if it.is_instance:raise RuntimeError(w.name)
   continue
  if not it.is_instance:
   if it.show_self and not w.hide_render:static+=len(w.data.loop_triangles)
   continue
  h=it.parent.original.name;n=w.original.name
  ptr=w.data.as_pointer()
  if ptr not in cache:cache[ptr]=len(w.data.loop_triangles)
  ct=cache[ptr];cost+=ct;nums[h]+=1
  row=h.encode()+b'\0'+np.array(it.matrix_world,'f').tobytes()
  raws.append(hashlib.sha256(row).digest())
  norm=hashlib.sha256(row+maps.get(n,n).encode()).digest();norms.append(norm)
  if h in hosts:
   hcost[h]+=ct
   idx=0
   if mode=='A':
    hits=[k for k,c in enumerate(triangleTable[h])if ct==c]
    if not hits:raise ValueError((n,h,ct,triangleTable[h],w.data.name))
    idx=tiers.get(n,hits[0]);assert idx in hits,(idx,h,hits)
   tier[idx]+=1;active[h+' :: '+str(idx)]+=1
  else:others.append(norm)
 def digest(rs):return sha(b''.join(sorted(rs)))
 a.update(instances=len(raws),static=static,expanded=cost,total=cost+static,target=sum(hcost.values()),counts=nums,tiers=tier,batches=active,cost=hcost,matrix=digest(raws),logical=digest(norms),untouched=digest(others),checkPeakKiB=peak())
 log('totals',a['instances'],static,cost,a['target'],tier)
 q['views'].append(a);write(T/('survey'+mode+'.json'),q);del raws,norms,others;trim()
