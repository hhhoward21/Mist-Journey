"""Compile the original HV44 surface into ray-aligned 128 m tiles with 8 m bins."""
from pathlib import Path
import numpy as np, hashlib,struct,json,shutil
src=Path(__file__).resolve().parent;root=src.parents[1];work=root.parent/'HiddenVillageAudit'
world=root/'HV_Assembled';to=world/'WeatherTiles';to.mkdir(exist_ok=True)
read=lambda p:json.loads(p.read_text(encoding='utf8'))
sha=lambda b:hashlib.sha256(b).hexdigest()
cells=read(world/'E3_Binary/Global_String_and_Family_Table.json')['cells']
grass=read(work/'MeadowCache/Meadow.json')
assert not grass['outside'] and set(grass['cells'])==set(cells)
for k,h in grass['cells'].items():
    p=work/f'MeadowCache/{k}.hvgrass'
    data=p.read_bytes()
    assert sha(data)==h['sha256'] and len(data)==16+32*h['count']
    ar=np.frombuffer(data,dtype='<f4',offset=16).reshape((-1,8))
    x,z=(int(v)for v in k.split('_'));assert struct.unpack('<4siii',data[:16])==(b'HVG1',x,z,len(ar))
    assert np.isfinite(ar[:,:7]).all()
    assert ((np.floor(-ar[:,0]/128)==x)&(np.floor(-ar[:,2]/128)==z)).all()
    assert ((ar[:,4]>=.7999)&(ar[:,4]<=1.2501)&(ar[:,6]>=.2099)&(ar[:,6]<=1.0001)).all()
    (to/p.name).write_bytes(data)
(to/'Meadow.json').write_bytes((work/'MeadowCache/Meadow.json').read_bytes())
print('Trace meadow',grass['count'],len(cells),flush=True)
ctrl=read(root/'Assets/HiddenVillage/Resources/HVSceneLight.json')['controls']
dx,dz=-ctrl['AW_WindX'],-ctrl['AW_WindY']
v=np.fromfile(work/'HV44.xyz',dtype='<f4').reshape(-1,3)
t=np.fromfile(work/'HV44.tri',dtype='<i4').reshape(-1,3)
assert len(v)==1719078 and len(t)==2772528 and t.min()>=0 and t.max()<len(v)
# A position follows a line parallel to (dx,-1,dz) iff x+dx*y and z+dz*y are constant.
v[:,0]+=dx*v[:,1];v[:,2]+=dz*v[:,1]
p=np.floor(v[:,::2]/8).astype(np.int32)[t]
a=p.min(1);count=p.max(1)-a+1;del p
n=count[:,0]*count[:,1]
tri=np.repeat(np.arange(len(t),dtype=np.int32),n)
offset=np.arange(len(tri),dtype=np.int32)-np.repeat(n.cumsum()-n,n)
bx=a[tri,0]+offset%count[tri,0];bz=a[tri,1]+offset//count[tri,0]
keys=(bx//16+512)*2048+bz//16+512
bins=(bx%16)*16+bz%16
order=np.argsort(keys*256+bins,kind='stable')
allkeys,first=np.unique(keys[order],return_index=True)
manifest={'format':1,'name':'HV44','dx':dx,'dz':dz,'triangles':len(t),'vertices':len(v),'refs':len(tri),'cells':{}}
assert np.all(np.bincount(tri)>0)
for j,k in enumerate(allkeys):
    x,z=int(k//2048-512),int(k%2048-512);key=f'{x}_{z}'
    rows=order[first[j]:first[j+1] if j+1<len(first) else len(order)]
    starts=np.zeros(257,dtype='<i4');starts[1:]=np.bincount(bins[rows],minlength=256).cumsum()
    assert starts[-1]==len(rows)
    geom=v[t[tri[rows]]].astype('<f4')
    blob=struct.pack('<4siii',b'HVR1',x,z,len(rows))+starts.tobytes()+geom.tobytes()
    (to/(key+'.hvrain')).write_bytes(blob)
    manifest['cells'][key]={'count':len(rows),'sha256':sha(blob)}
(to/'Rain.json').write_text(json.dumps(manifest,separators=(',',':')),encoding='utf8')
print('Trace rain',len(v),len(t),len(tri),len(allkeys))
