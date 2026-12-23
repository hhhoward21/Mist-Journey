import bpy as b,numpy as np,sys,os,json,time,gc,resource,hashlib,collections,ctypes
from pathlib import Path
D=b.data;S=b.context.scene;P=Path(__file__).resolve().parent
def raw(data,prop,n=1,dtype='f'):
 a=np.empty(len(data)*n,dtype)
 if a.size:data.foreach_get(prop,a)
 return a
def sha(v):return hashlib.sha256(v).hexdigest()
def filehash(p):
 with open(p,'rb')as h:return hashlib.file_digest(h,'sha256').hexdigest()
def write(p,d):Path(p).write_text(json.dumps(d,ensure_ascii=False,indent=1,default=lambda a:a.item()if isinstance(a,np.generic)else str(a)))
def read(p):return json.loads(Path(p).read_text())
def log(*args):print(*args,'peakKiB',resource.getrusage(resource.RUSAGE_SELF).ru_maxrss,flush=True)
def trim():
 gc.collect();ctypes.CDLL('libc.so.6').malloc_trim(0)
def stats():
 return dict(objects=len(D.objects),meshes=len(D.meshes),verts=sum(len(m.vertices)for m in D.meshes),triangles=sum(len(m.loop_triangles)for m in D.meshes),faces=sum(len(m.polygons)for m in D.meshes),localVerts=sum(len(m.vertices)for m in D.meshes if not m.library),localTriangles=sum(len(m.loop_triangles)for m in D.meshes if not m.library),materials=len(D.materials),images=len(D.images),packed=sum(x.packed_file.size for x in D.images if x.packed_file),frame=S.frame_current,camera=S.camera.name)
def attr(a):
 q={'FLOAT':('value',1,'f'),'INT':('value',1,'i'),'FLOAT_VECTOR':('vector',3,'f'),'FLOAT_COLOR':('color',4,'f'),'BYTE_COLOR':('color',4,'f'),'INT8':('value',1,'i'),'BOOLEAN':('value',1,'?'),'FLOAT2':('vector',2,'f'),'INT32_2D':('value',2,'i'),'INT16_2D':('value',2,'i'),'QUATERNION':('value',4,'f'),'FLOAT4X4':('value',16,'f')}
 key,n,dt=q[a.data_type]
 return raw(a.data,key,n,dt)
MASK=['B3_LegacyLeaf','B41_shell','B42_swap']
def signature(m,full=False):
 d=dict(v=len(m.vertices),f=len(m.polygons),pos=sha(raw(m.vertices,'co',3)),tri=sha(raw(m.loop_triangles,'vertices',3,'i')),mat=sha(raw(m.polygons,'material_index',1,'i')),slot=[x.name if x else None for x in m.materials],uv=[x.name for x in m.uv_layers],color=[x.name for x in m.color_attributes])
 d['attrs']={}
 for a in m.attributes:
  if not full and (a.name in MASK or a.name.startswith(('.','AW4_')) or a.name=='position'):continue
  if a.name in ['.edge_verts','.corner_vert','.corner_edge']:continue
  d['attrs'][a.name]=[a.domain,a.data_type,sha(attr(a))]
 if full:
  d.update(edges=sha(raw(m.edges,'vertices',2,'i')),loops=sha(raw(m.loops,'vertex_index',1,'i')),le=sha(raw(m.loops,'edge_index',1,'i')),norm=sha(raw(m.corner_normals,'vector',3)))
 return d
def lods():
 return {n:[o.name for o in D.collections[n].objects]for n in ('B3_LOD0','B3_LOD1','B3_LOD2','13_B3_Collision_Proxies')}
MASKS=['B3 • Retain architecture and wood','B41 • Reveal stems and climbing stems only','B42 · Original leaf faces only']
WEATHER=['AW4_SunShelter','AW4_SurfaceShelter']
def mod(m):return m.node_group.name if m.type=='NODES'and m.node_group else '-'
def mods(o,names):return [m for m in o.modifiers if mod(m)in names]
def update():
 S.frame_set(1);b.context.view_layer.update()
 return b.context.evaluated_depsgraph_get()
def shelter(a):
 return {n.name:dict(domain=n.domain,type=n.data_type,size=len(n.data),digest=sha(attr(n)),nz=int(np.count_nonzero(attr(n)))) for n in a.attributes if n.name in ['AW4_cover','AW4_sunblock']}
