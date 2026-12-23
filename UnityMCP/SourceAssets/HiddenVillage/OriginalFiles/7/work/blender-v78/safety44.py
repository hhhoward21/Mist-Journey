"""Independent unpacked image verification, full B3 instance matrices per camera and live rain regression."""
import sys,struct
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from common44 import *
T=Path(sys.argv[-2]);key=sys.argv[-1];before=key=='K'
out=dict(textures={},liveRain={},views={},objectSlots={},zeroUsers={})
ref=read(T/'images.json');dg=update()
for pool in (D.meshes,D.images,D.materials,D.node_groups):
 out['zeroUsers'][pool.__class__.__name__+str(len(pool))]=[q.name for q in pool if not q.users]
out['missingDrivers']=[(o.name,c.data_path)for o in [*D.node_groups,*D.materials,*D.objects,*[m.node_tree for m in D.materials if m.node_tree],S]if o.animation_data for c in o.animation_data.drivers if not c.driver.is_valid]
for ob in S.objects:
 if ob.type=='MESH' and ob.name!='AW4_RainShelter':out['objectSlots'][ob.name]=[s.material.name if s.material else None for s in ob.material_slots]
out['lodInfo']=[(n.inputs[0].default_value.name,bool(n.inputs[0].default_value.library))for n in D.node_groups['B3 • Linked crowns and ground flora'].nodes if n.type=='COLLECTION_INFO']
out['badLinks']=[g.name for g in [*D.node_groups,*[m.node_tree for m in D.materials if m.node_tree]]if any(not l.is_valid for l in g.links)]
out['effectiveModifiers']=collections.Counter(mod(m) for o in D.objects for m in o.modifiers if mod(m) in MASKS+WEATHER)
for im in D.images:
 if im.source!="FILE":continue
 if not before:
  assert im.filepath.startswith('//../textures/' if im.library else '//textures/'),im.filepath
  assert not im.packed_file
  assert Path(b.path.abspath(im.filepath,library=im.library)).is_file()
 name=ref[im.name]['path'] if before else Path(im.filepath).name
 w,h=im.size;assert w>0 and h>0,(im.name,w,h)
 a=np.empty(len(im.pixels),'f');im.pixels.foreach_get(a)
 data=dict(size=[w,h],alpha=im.alpha_mode,space=im.colorspace_settings.name,rgba=sha(a))
 if name in out['textures']:assert data==out['textures'][name]
 out['textures'][name]=data
 del a;im.buffers_free()
log('decoded',len(out['textures']))
if not before:
 assert 'AW4_RainShelter'not in D.objects and 'AW4_RainShelter'not in D.meshes
 assert not any(c.library is None for c in [D.collections[n]for n in lods()])
 assert all(o.library for n in lods() for o in D.collections[n].objects)
 assert not any(im.packed_file for im in D.images)
 m=D.objects['HV44 • Dynamic rain contact'].data
 assert m.library and not D.objects['HV44 • Dynamic rain contact'].users_collection
 out['externalRayTargetSHA']=sha(raw(m.vertices,'co',3).reshape(-1,3)[raw(m.loop_triangles,'vertices',3,'i').reshape(-1,3)])
 assert out['externalRayTargetSHA']==read(T/'clean.json')['collider']['triangleSHA']
for n in ['b4-01-grand-aqueduct-hero','b3-01-giant-rimwood-forest','b2-09-lake-estuary','b4-03-village-center-roofs','b3-11-western-sakura-avenue']:
 S.camera=D.objects[n];dg=update();hashes=[]
 for it in dg.object_instances:
  if not it.is_instance or not it.parent:continue
  name=it.parent.original.name
  if not name.startswith('B3 •'):continue
  hashes.append(hashlib.sha256((name+'\0'+it.object.original.name+'\0').encode()+np.asarray(it.matrix_world,'f').tobytes()).digest())
 out['views'][n]=dict(count=len(hashes),hash=sha(b''.join(sorted(hashes))))
 log(n,len(hashes))
# Rain-only, unsaved camera-dependent sample, same settings on both sides.
for ob in S.objects:
 if ob.type in ('MESH','CURVE') and ob.name not in ('Rain_Field','AW_EaveDrops','AW4_RainShelter'):ob.hide_viewport=True
for k in ['Rain_Field','AW_EaveDrops']:D.objects[k].modifiers[0].show_viewport=True
S['AW_Quality']=2;S['AW_Rain']=1.;S['AW_DryStart']=-1.;S['AW_Residual']=0.;S['AW_Shelter']=True
for name in ['b4-05-wayside-thatch-hut','b4-11-village-lane-eye-level']:
 S.camera=D.objects[name]
 for f,x,y in [(5,0.,0.),(21,.092,.015),(47,.38,0.)]:
  S['AW_WindX']=x;S['AW_WindY']=y;S.update_tag();S.frame_set(f);b.context.view_layer.update()
  L=[];R=[]
  for it in b.context.evaluated_depsgraph_get().object_instances:
   if not it.is_instance or not it.parent or it.parent.original.name!='Rain_Field':continue
   a=np.asarray(it.matrix_world,'f')
   L.append(sha(a));R.append(sha(np.ascontiguousarray(a[:3,3])))
  out['liveRain'][name+'@'+str(f)]=[len(L),sha(''.join(sorted(L)).encode()),sha(''.join(sorted(R)).encode())]
  log('rain',name,f,len(L))
write(T/(key+'-safe.json'),out);log('SAFETY COMPLETE')
