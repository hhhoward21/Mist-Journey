"""One clean Blender process per input, frame one. Hash evaluated meshes and complete instance matrix multiset."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from common44 import *
T=Path(sys.argv[-2]);key=sys.argv[-1];before=key=='K'
names={}
def dep(ids):
 todo=list(ids);known=set(todo)
 while todo:
  q=todo.pop()
  for v in inverse.get(q,()):
   if v in known:continue
   known.add(v);todo.append(v)
 return known
if before:
 inverse=collections.defaultdict(list)
 for x,us in D.user_map().items():
  for y in us:inverse[y].append(x)
 for ls in [[D.collections['B3 • model bank'],D.collections['13_B3_Collision_Proxies']],[D.objects['AW4_RainShelter']]]:
  log('deps',ls[0].name,collections.Counter(x.bl_rna.identifier for x in dep(ls)))
 risky=dep([S]);print('scene deps',len(risky),'scene users',collections.Counter(q.bl_rna.identifier for q in D.user_map(subset=[S])[S]))
 log('risk',[(m.name,len(m.vertices)) for m in D.meshes if len(m.vertices)>30000 and S in dep([m])][:5])
 for n in names:
  if names[n]['original']==names[n]['count']:
   o=D.objects[n];log('zero',n,[(q.bl_rna.identifier,q.name)for q in D.user_map(subset=[o])[o]])
 p=T/'original';p.mkdir(exist_ok=True)
 images={}
 for im in D.images:
  if not im.packed_file:continue
  data=im.packed_file.data;hh=sha(data);ext='.png' if data.startswith(b'\x89PNG') else '.jpg';fn='HV_'+hh[:24]+ext
  (p/fn).write_bytes(data)
  images[im.name]=dict(path=fn,sha=hh,bytes=len(data),space=im.colorspace_settings.name,alpha=im.alpha_mode)
 write(T/'images.json',images)
log('start',key)
dg=update()
q=dict(stats=stats(),size=Path(D.filepath).stat().st_size,sha256=filehash(D.filepath),order=lods(),libraries=[l.filepath for l in D.libraries])
q['objs']={};q['ev']={};q['masks']={};q['othermods']={}
q['missing']=[x.name for x in D.images if x.source=='FILE' and not x.packed_file and not Path(b.path.abspath(x.filepath,library=x.library)).is_file()]
for o in S.objects:
 if o.name in ('AW4_RainShelter','HV44 • Dynamic rain contact'):continue
 w=o.evaluated_get(dg)
 q['objs'][o.name]=[o.type,sha(np.array(w.matrix_world,'f')),o.hide_render,o.hide_viewport,o.hide_get(),sorted(c.name for c in o.users_collection)]
 q['othermods'][o.name]=[(m.name,m.type,mod(m),m.show_render,m.show_viewport)for m in o.modifiers if mod(m) not in MASKS+WEATHER]
 if o.type=='MESH':
  m=w.data
  try:
   d=signature(m);d['slot']=[s.material.name if s.material else None for s in w.material_slots];d['normal']=sha(raw(m.corner_normals,'vector',3))
  except Exception:log('failed mesh',o.name,[(a.name,a.data_type)for a in m.attributes]);raise
  q['ev'][o.name]=d
  if o.name in names:q['masks'][o.name]=dict(points=len(m.vertices),polygons=len(m.polygons))
log('measured',len(q['ev']))
owners={o.name:k for k in ('11_B3_Forest_Upgrades','12_B3_Understory')for o in D.collections[k].objects}
ids=collections.defaultdict(list);sample={}
from setup44e import sourceSig
plan=read(T/'plan.json');seen={};records={}
aliases={r['names'][0]:n for n,r in read(T/'plan.json')['full'].items()}
for it in dg.object_instances:
 if not it.is_instance or not it.parent:continue
 name=it.parent.original.name
 if name in plan['hosts'] and key in ('F','B','A'):
  obj=it.object;m=obj.data;ptr=m.as_pointer()
  if ptr not in seen:seen[ptr]=sourceSig(m)
  tag=sha(json.dumps(seen[ptr]).encode())
  row=records.setdefault(name,{}).setdefault(tag,dict(sig=seen[ptr],samples=0))
  row['samples']+=1
 x=it.object.original.name
 x=aliases.get(x,x)
 row=x.encode()+b'\0'+np.array(it.matrix_world,'f').tobytes()
 ids[name].append(hashlib.sha256(row).digest())
 if name in owners and name not in sample:sample[name]=[x,np.array(it.matrix_world).tolist()]
q['ins']={n:[len(v),sha(b''.join(sorted(v)))]for n,v in ids.items()}
q['evaluatedPrototypeGeometry']=records
q['groups']={k:sum(len(ids[n]) for n in owners if owners[n]==k) for k in set(owners.values())}
q['b3']={n:q['ins'].get(n,[0,''])for n in owners};q['sample']=sample
q['all']=sum(len(v) for v in ids.values())
q['weather']={n:shelter(D.objects[n].evaluated_get(dg).data)for n in read(T/'weather.json')}
q['maskAttrs']=[(m.name,a.name,int(np.count_nonzero(attr(a))))for m in D.meshes for a in m.attributes if a.name in MASK]
q['missingIDs']=[item.name for collection in [D.meshes,D.collections,D.objects,D.materials,D.libraries,D.images]for item in collection if item.is_missing]
write(T/(key+'-measure.json'),q);log('instances',q['groups'],q['all'],'missing',q['missing'])
