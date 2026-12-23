"""Offline reference equations. Takes the real assembled directory and C# Look audit path."""
import sys, hashlib, json, collections
from pathlib import Path
from PIL import Image
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from hv_contracts import geometry,check,read,write
root=Path(__file__).resolve().parents[2]
a=Path(sys.argv[1]);audit=Path(sys.argv[2])
look=read(audit)
mask=read(a/'E2/Streaming/Grass_System_Data.json')['mask']
with Image.open(a/mask['file']) as pic:
 check(pic.size==(4096,4096) and hashlib.sha256(pic.getchannel('R').tobytes()).hexdigest()==look['maskR8SHA'],'R8 mask checksum')
index=read(root/'HiddenVillage_Unity6_URP/Assets/HiddenVillage/Resources/HVSurfaceIndex.json')
geo=read(a/'E3_Binary/Vertex_Channel_Manifest.json')['files']
cases=collections.defaultdict(collections.Counter);flow=set();profiles=collections.Counter();byFamily=collections.Counter()
def sat(s):return np.clip(s,0,1)
sizes=[];noMotion=[]
for file,variantIds in index['routes'].items():
 vs=[index['variants'][i]for i in variantIds];info=geo[file]
 for v in vs:
  byFamily[v['family']]+=1
  if v['family']=='Water':
   profiles[v['profile']]+=1
   check(v['flow']==info['flow'] and v['wind']==0,'water mismatch')
   if info['flow']==1:flow.add(info['source'])
 if not any(v['wind']for v in vs):continue
 model,attrs,parts,arr,digest=geometry(a/file)
 check(digest==info['sha256'] and len(parts)==len(vs),'file or primitive count mismatch')
 for part,v in zip(parts,vs):
  mode=v['wind']
  if not mode:continue
  ids=np.unique(arr(part['indices']))
  def col(k,j=0):return arr(attrs[k])[ids,j].astype(np.float32)
  if mode==1:
   lock=sat(col('TEXCOORD_3'));rootMask=lock>=np.float32(.9999)
   weight=np.where(rootMask,0,sat(col('TEXCOORD_1'))*(1-lock))
   check(info['flow']!=1 and np.isfinite(col('TEXCOORD_2')).all(),file)
  elif mode==2:
   check(info['translation'][1]==0,file)
   h=sat((col('POSITION',1)-v['low'])/max(.001,v['height']))
   rootMask=h<=np.float32(.03);u=sat((h-.03)/.97);weight=u*u*(3-2*u)
  elif mode==3:
   t=sat(col('_BLADETIP'));wind=sat(col('_HV_WIND'))if '_HV_WIND'in attrs else np.ones_like(t)
   rootMask=(t==0)|(wind==0);weight=t*wind
  else:raise ValueError(mode)
  check(np.isfinite(weight).all() and weight.min()>=0 and weight.max()<=1,'wind limit')
  check(not np.any(weight[rootMask]),'moving locked anchor')
  if not np.any(weight):noMotion.append([file,v['key']])
  cases[mode].update(primitives=1,vertexReferences=len(ids),zeroWeights=int(np.sum(weight==0)),lockedSamples=int(rootMask.sum()),movingSamples=int((weight>0).sum()),noExplicitLockInDraw=int(not rootMask.any()))
check(flow=={'O1976','O2287'}and len(profiles)==8 and set(cases)=={1,2,3},'profile coverage')
results=dict(test='CPU reference by distinct vertex per primitive, not a GPU capture',maskRedPillowMatchesCSharp=True,primitiveFamilies=byFamily,water=profiles,UV1Flow=sorted(flow),windModes=cases,lockedMoved=0,noWeights=noMotion)
write(audit.parent/'B4_4E3C_Wind_Audit.json',results);print(byFamily,profiles,dict(cases),len(noMotion))
