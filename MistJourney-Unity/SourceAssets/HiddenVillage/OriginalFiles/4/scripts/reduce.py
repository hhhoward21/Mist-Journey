import sys,bpy as b
from pathlib import Path as P
sys.path.insert(0,str(P(__file__).resolve().parent))
from core import *
sys.path.insert(0,str(P('src/work/blender-v78').resolve()))
from common44 import raw,attr,log
D=b.data;sc=D.scenes.new('Export simplification only');b.context.window.scene=sc
data={};dest=T/'far';dest.mkdir(exist_ok=True)
for n in sorted(get('visible'),key=lambda s:-int(obs[s]['group'][0].startswith('16_'))):
 o=obs[n];herb=o['group'][0].startswith('16_');kind=land(n,o)
 if not herb and (not kind or water(n,o)):continue
 if o['tri']<64:continue
 m=D.objects[n].data.copy()
 if len(m.loop_triangles)!=o['tri']:D.meshes.remove(m);continue
 obj=D.objects.new('staging',m);sc.collection.objects.link(obj)
 mod=obj.modifiers.new('3D QEM','DECIMATE');mod.use_collapse_triangulate=True
 mod.ratio=.275 if herb else (.16 if kind=='Horizon_Shell'else .21)
 dg=b.context.evaluated_depsgraph_get()
 w=obj.evaluated_get(dg).data
 if w.polygons:
  d=dict(p=raw(w.vertices,'co',3).reshape(-1,3),n=raw(w.corner_normals,'vector',3).reshape(-1,3),ix=raw(w.loops,'vertex_index',1,'i'),f=raw(w.loop_triangles,'loops',3,'i').reshape(-1,3),mi=raw(w.loop_triangles,'material_index',1,'i'),poly=raw(w.loop_triangles,'polygon_index',1,'i'))
  for i,u in enumerate(w.uv_layers):d['uv'+str(i)]=raw(u.data,'uv',2).reshape(-1,2)
  for i,c in enumerate(w.color_attributes):d['col'+str(i)]=raw(c.data,'color',4).reshape(-1,4)
  for at in w.attributes:
   if at.name.startswith('.')or at.name in ['position','custom_normal','sharp_face','material_index','sharp_edge']+o['uv']+o['color'] or not at.data:continue
   d['at'+at.name]=attr(at).reshape(len(at.data),-1)
  np.savez(dest/(o['id']+'.npz'),**d);data[n]=len(d['f'])
 D.objects.remove(obj,do_unlink=True);D.meshes.remove(m)
 if len(data)%10==0:log(len(data),n)
save('reduced',data);log('done',len(data))
