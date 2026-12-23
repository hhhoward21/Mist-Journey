"""Check oblique extents of the adapted bushes at 5-degree increments about the vertical axis."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
data=read(T/'bank.json')
ext=(E/'lib/Hidden_Village_Derived_LOD.blend').resolve()
with D.libraries.load(str(ext),link=True)as(src,dst):
 assert len(src.objects)==len(src.meshes)==88 and not src.scenes
 dst.objects=src.objects
assert not any(i.packed_file for i in D.images)
for i in D.images:
 if i.source=='FILE':
  assert i.filepath.startswith('//../textures/') and Path(b.path.abspath(i.filepath,library=i.library)).is_file()
def spans(points):
 t=np.deg2rad(np.arange(0,180,5))
 mat=np.array([np.cos(t),np.sin(t)],'f')
 proj=points[:,:2]@mat
 return proj.max(0)-proj.min(0)
def fmt(arr):return [float(v)for v in arr]
d={}
for name,r in data['entries'].items():
 base=np.load(T/('raw%02d.npz'%r['id']))['v']
 for q in r['levels']:
  m=D.objects[q['name']].data
  assert q['sig']==sourceSig(m)
  v=raw(m.vertices,'co',3).reshape(-1,3)
  assert q['rank']==3 and np.isfinite(v).all()
  assert q['sourceUV']==q['uv'] and q['uvValid'] and q['normalValid']
  if not r['bush']:continue
  ratio=spans(v)/spans(base)
  d[q['name']]=dict(base=name,level=q['level'],anglesDeg=list(range(0,180,5)),widthRatio=fmt(ratio),min=float(ratio.min()),max=float(ratio.max()),mean=float(ratio.mean()))
write(T/'extent.json',d)
print('Checked 88 meshes in standalone library')
for j in [1,2]:
 v=[q for q in d.values() if q['level']==j]
 print(j,min(q['min'] for q in v),max(q['max']for q in v))
