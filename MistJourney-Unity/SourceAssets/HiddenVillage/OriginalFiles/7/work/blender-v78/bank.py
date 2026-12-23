"""Only detached copies in a throwaway scene are simplified. No write into source libraries."""
import sys,bmesh
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
plan=read(T/'plan.json')
scene=D.scenes.new('HV build only');b.context.window.scene=scene
bank=D.collections.new('HV Derived • adapted flora');names={};tex={};records={};fail=[]
def material(mat):
 if mat in names:return names[mat]
 name=mat.name
 if not mat.library:mat.name='Original.temporary.'+name
 cp=mat.copy();cp.name=name;names[mat]=cp
 assert cp.name==name,(name,cp.name)
 cp.animation_data_clear()
 if cp.node_tree:localnodes(cp.node_tree)
 return cp
groups={}
def localnodes(nt):
  if nt.animation_data:log('stripped scene driver on TEMPORARY bank material',nt.name);nt.animation_data_clear()
  for nd in nt.nodes:
   if nd.type=="GROUP" and nd.node_tree:
    group=nd.node_tree
    if group not in groups:
     groups[group]=group.copy();localnodes(groups[group])
    nd.node_tree=groups[group]
   if nd.type!='TEX_IMAGE' or nd.image is None:continue
   i=nd.image
   if i not in tex:
    path=Path(b.path.abspath(i.filepath,library=i.library)).resolve()
    assert path.is_file() and not i.packed_file
    t=i.copy();t.filepath_raw='//../textures/'+path.name
    assert t.colorspace_settings.name==i.colorspace_settings.name and t.alpha_mode==i.alpha_mode
    tex[i]=t
   nd.image=tex[i]
def fit(m,lo,hi):
 v=raw(m.vertices,'co',3).reshape(-1,3).astype('d')
 x=v.min(0);y=v.max(0);v=lo+(v-x)*(hi-lo)/np.maximum(y-x,1e-10)
 m.vertices.foreach_set('co',np.ascontiguousarray(v,dtype='f').ravel())
 m.update()
 return v
def bbox(v):return np.array([v.min(0),v.max(0)])
for key,d in plan['derived'].items():
 m=D.objects[d['names'][0]].data
 assert sourceSig(m)[:5]==d['sig'][:5]
 slots=[material(mat) for mat in m.materials]
 base=raw(m.vertices,'co',3).reshape(-1,3)
 bounds=bbox(base)
 idx=d['id'];r=dict(id=idx,prototype=d['names'],source=key,srcSig=d['sig'],original=d['tri'],bounds=bounds.tolist(),bush=d['bush'],levels=[])
 records[key]=r
 for j in [1,2]:
  cp=m.copy()
  if d['bush']:
   subset=np.load(T/('crown%02d-%d.npz'%(idx,j)))
   cp.vertices.foreach_set('co',subset['co'].ravel());bm=bmesh.new();bm.from_mesh(cp)
   bmesh.ops.delete(bm,geom=[v for v,k in zip(bm.verts,subset['keep']) if not k],context='VERTS')
   bm.to_mesh(cp);bm.free()
  anchor=None
  if idx in {8,13,19,21,27,28,38,43,44}:
   anchor=m.copy()
   for part in [cp,anchor]:
    bm=bmesh.new();bm.from_mesh(part)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if (f.material_index==len(slots)-1)!=(part==anchor)],context='FACES')
    bm.to_mesh(part);bm.free()
  nm='HVE1_%03d.L%d'%(idx,j)
  obj=D.objects.new('Processing',cp);scene.collection.objects.link(obj)
  n=d['tri']
  target=([0,3470,584] if d['bush'] else [0,int(n*.46),min(345,int(n*.225))])[j]
  if anchor:
   if j==2:target=min(345,int(n*.32))
   target-=len(anchor.loop_triangles)
  modif=obj.modifiers.new('Shape-preserving collapse','DECIMATE');modif.use_collapse_triangulate=True
  modif.ratio=target/len(cp.loop_triangles)
  dg=b.context.evaluated_depsgraph_get()
  out=D.meshes.new_from_object(obj.evaluated_get(dg),preserve_all_data_layers=True,depsgraph=dg)
  D.objects.remove(obj,do_unlink=True);D.meshes.remove(cp)
  if anchor:
   bm=bmesh.new();bm.from_mesh(out);bm.from_mesh(anchor);bm.to_mesh(out);bm.free();D.meshes.remove(anchor)
  out.name=nm
  for i,mat in enumerate(slots):out.materials[i]=mat
  v=fit(out,*bounds)
  tri=len(out.loop_triangles)
  cnt=np.bincount(raw(out.loop_triangles,'material_index',1,'i'),minlength=len(slots))
  orig=np.bincount(raw(m.loop_triangles,'material_index',1,'i'),minlength=len(slots))
  normals=raw(out.corner_normals,'vector',3).reshape(-1,3)
  report=dict(level=j,name=nm,tri=tri,vertices=len(v),slots=[m.name for m in slots],materials=cnt.tolist(),sourceMat=orig.tolist(),bboxError=float(np.max(np.abs(bbox(raw(out.vertices,'co',3).reshape(-1,3))-bounds))),rank=int(np.linalg.matrix_rank(v-v.mean(0))),uv=len(out.uv_layers),sourceUV=len(m.uv_layers),customNormals=out.has_custom_normals,srcCustomNormals=m.has_custom_normals,uvValid=all(np.isfinite(raw(uv.data,'uv',2)).all() for uv in out.uv_layers),normalValid=bool(np.isfinite(normals).all()),sig=sourceSig(out))
  r['levels'].append(report)
  if np.any((cnt==0)&(orig!=0)) or report['bboxError']>1e-6 or report['uv']!=report['sourceUV'] or not report['normalValid'] or not report['uvValid'] or (not (300<=tri<=600 if j==2 else 0<tri<=3500) if d['bush'] else not (0<tri<=350 if j==2 else .35*n<=tri<=.50*n)):fail.append((idx,j,tri,cnt.tolist(),orig.tolist(),report['bboxError']))
  ob=D.objects.new(nm,out);ob['HV_master']=key;ob['HV_tier']=j;ob['HV_sourceSHA']=d['sig'][0]
  bank.objects.link(ob)
 log('built',idx,n,[v['tri'] for v in r['levels']])
write(T/'bank.json',dict(entries=records,materials=len(names),images=len(tex),fail=fail))
log('FAIL',fail)
assert not fail
path=E/'lib/Hidden_Village_Derived_LOD.blend'
D.libraries.write(str(path.resolve()),{bank},fake_user=True,compress=True,path_remap='NONE')
log('bank complete',path.stat().st_size)

with D.libraries.load(str(path.resolve()))as(src,dst):
 assert len(src.objects)==len(src.meshes)==88 and not src.scenes
