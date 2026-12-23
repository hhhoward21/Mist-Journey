"""Disposable Blender process. No write to any input or .blend."""
from pathlib import Path as P
import bpy as b,sys,json,csv,collections,hashlib,numpy as np,os,time
D=b.data;S=b.context.scene;t=P('tmp');dest=t/'mesh';dest.mkdir(exist_ok=True)
sys.path.insert(0,str(P('src/work/blender-v78').resolve()))
from common44 import raw,attr,sha,update,log,trim
a=json.loads(P('src/Validation/B4_4E1_LOD_Audit.json').read_text())
C=list(csv.DictReader((t/'hist/Validation/data/Object_Census.csv').open(encoding='utf-8-sig')))
H=list(csv.DictReader((t/'hist/Validation/data/Point_hosts.csv').open(encoding='utf-8-sig')))
key={r['object']:r['id'] for r in C};hosts={r['object']:r for r in H}
def put(name,x):(t/(name+'.json')).write_text(json.dumps(x,ensure_ascii=False,default=lambda k:k.item() if isinstance(k,np.generic)else str(k)))
assert S['HV_Flora_LOD_Mode']==1 and len(S.objects)==2312
def scan(tag):
 dg=update();d=collections.defaultdict(list);names=collections.defaultdict(list);cache={};visible=set()
 for it in dg.object_instances:
  w=it.object
  if not it.is_instance:
   if w.type=='MESH'and it.show_self and not w.hide_render and len(w.data.polygons):visible.add(w.original.name)
   continue
  h=it.parent.original.name;assert h in hosts,h
  x=w.original.name;m=w.data;k=m.as_pointer()
  if k not in cache:cache[k]=(x,m.name,len(m.loop_triangles))
  d[h].append(np.asarray(it.matrix_world,'f'));names[h].append(cache[k])
 count={k:len(v) for k,v in d.items()}
 log(tag,sum(count.values()),len(visible),len(count))
 put(tag+'counts',count)
 if tag!='full':
  ref=a['performance']['cameraData']['F']['views'][5 if tag=='tea'else 4];assert count==ref['counts']
  digest=sha(b''.join(sorted(hashlib.sha256(n.encode()+b'\0'+mat.tobytes()).digest()for n,ms in d.items()for mat in ms)))
  assert digest==ref['matrix'];put(tag+'proof',dict(matrix=digest,instances=sum(count.values()),camera=S.camera.name))
 else:
  for n,ms in d.items():
   keys=list(dict.fromkeys(names[n]));lookup={k:j for j,k in enumerate(keys)}
   np.savez(t/(key[n]+'.npz'),mat=np.stack(ms),variants=keys,ix=[lookup[k]for k in names[n]])
  put('variants',{n:list(dict.fromkeys(v))for n,v in names.items()})
  put('visible',sorted(visible))
 return dg
S['HV_Flora_LOD_Mode']=0;S.update_tag();stored=S.camera;scan('stored')
from mathutils import Matrix
cam=D.objects.new('E2 temporary probe',D.cameras.new('E2 probe'));S.collection.objects.link(cam)
cam.matrix_world=Matrix(a['performance']['views'][5]['render']['F']['world']);S.camera=cam
scan('tea');S.camera=stored;D.objects.remove(cam,do_unlink=True)
changed={}
for r in H:
 n=r['object']
 if not n.startswith('B4 '):continue
 o=S.objects[n];g=o.modifiers[0].node_group
 nd=next(x for x in g.nodes if x.type=='MATH' and x.operation=='LESS_THAN')
 assert nd.inputs[0].links[0].from_node.operation=='DISTANCE'
 changed[n]=nd.inputs[1].default_value;nd.inputs[1].default_value=1e8;g.update_tag()
assert len(changed)==38;put('disarmed',changed)
dg=scan('full');trim()
def ident(x):return ((P(x.library.filepath).stem if x.library else 'A')+'|'+x.name) if x else None
def simple(x):
 if isinstance(x,(int,float,str,bool))or x is None:return x
 if isinstance(x,b.types.ID):return ident(x)
 if hasattr(x,'to_dict'):return x.to_dict()
 try:return list(x)
 except:return str(x)
def props(o):return {k:simple(v)for k,v in o.items() if k!='_RNA_UI'}
def graph(g):
 if not g:return None
 nodes={}
 for n in g.nodes:
  z=dict(type=n.bl_idname,inputs={str(i)+' '+s.name:simple(s.default_value) for i,s in enumerate(n.inputs) if not s.is_linked and hasattr(s,'default_value') and s.enabled})
  for f in ['operation','attribute_name','interpolation','projection','projection_blend','uv_map','blend_type','vector_type','extension','data_type','space','image','node_tree','mute','distribution','mode','label','noise_dimensions','clamp','object']:
   if hasattr(n,f):z[f]=simple(getattr(n,f))
  if hasattr(n,'color_ramp'):z['ramp']=[[e.position,list(e.color)]for e in n.color_ramp.elements]
  if n.type in ('VALUE','RGB'):z['output']=simple(n.outputs[0].default_value)
  nodes[n.name]=z
 return dict(nodes=nodes,links=[[l.from_node.name,l.from_socket.identifier,l.to_node.name,l.to_socket.identifier]for l in g.links if l.is_valid],drivers=[(c.data_path,c.driver.expression,[[(v.name,t.data_path)for t in v.targets]for v in c.driver.variables])for c in g.animation_data.drivers]if g.animation_data else [])
put('materials',{ident(m):dict(name=m.name,roughness=m.roughness,metallic=m.metallic,base=list(m.diffuse_color),props=props(m),backface=m.use_backface_culling,blend=m.surface_render_method,graph=graph(m.node_tree))for m in D.materials})
put('groups',{ident(g):graph(g)for g in D.node_groups})
put('images',{ident(i):[P(i.filepath).name,i.colorspace_settings.name,i.alpha_mode]for i in D.images if i.source=='FILE'})
put('scene',props(S));log('graphs')
data={};used=set()
for j,o in enumerate(sorted(D.objects,key=lambda q:q.name)):
 n=o.name
 if n not in key:key[n]='X%04d'%j
 assert n not in used,n
 used.add(n);w=o.evaluated_get(dg)
 desc=dict(id=key[n],name=n,group=[c.name for c in o.users_collection],lib=ident(o).split('|')[0],scene=n in S.objects,kind=o.type,mat=np.asarray(w.matrix_world).tolist(),props=props(o),hidden=[o.hide_viewport,o.hide_render],mods=[(i.name,ident(i.node_group)if i.type=='NODES' else i.type,i.show_viewport,i.show_render)for i in o.modifiers])
 if o.type=='CAMERA':desc.update(lens=o.data.lens,sensor=o.data.sensor_width,clip=[o.data.clip_start,o.data.clip_end])
 if o.type=='LIGHT':desc.update(color=list(o.data.color),energy=o.data.energy,light=o.data.type)
 data[n]=desc
 if o.type!='MESH' or n=='HV44 • Dynamic rain contact':continue
 m=w.data
 if n in hosts:
  om=o.data;d={at.name:attr(at).reshape(len(at.data),-1)for at in om.attributes if at.domain=='POINT' and len(at.data) and not at.name.startswith('.')}
  assert len(d['position'])==int(hosts[n]['count'])
  np.savez(t/('pt'+key[n]+'.npz'),**d)
 desc.update(tri=len(m.loop_triangles),base=len(o.data.loop_triangles),verts=len(m.vertices),mesh=ident(o.data),materials=[ident(s.material) for s in w.material_slots])
 if not len(m.polygons):continue
 desc['attributes']=[(at.name,at.data_type,at.domain)for at in m.attributes]
 desc['uv']=[u.name for u in m.uv_layers];desc['color']=[c.name for c in m.color_attributes]
 d=dict(p=raw(m.vertices,'co',3).reshape(-1,3),n=raw(m.corner_normals,'vector',3).reshape(-1,3),ix=raw(m.loops,'vertex_index',1,'i'),f=raw(m.loop_triangles,'loops',3,'i').reshape(-1,3),mi=raw(m.loop_triangles,'material_index',1,'i'),poly=raw(m.loop_triangles,'polygon_index',1,'i'))
 for i,u in enumerate(m.uv_layers):d['uv'+str(i)]=raw(u.data,'uv',2).reshape(-1,2)
 for i,c in enumerate(m.color_attributes):d['col'+str(i)]=raw(c.data,'color',4).reshape(-1,4)
 for at in m.attributes:
  if at.name.startswith('.')or at.name in ['position','custom_normal','sharp_face','material_index']+desc['uv']+desc['color'] or not at.data:continue
  try:d['at'+at.name]=attr(at).reshape(len(at.data),-1)
  except:log('unknown attribute',n,at.name,at.data_type)
 desc['bbox']=[d['p'].min(0).tolist(),d['p'].max(0).tolist()]
 np.savez(dest/(key[n]+'.npz'),**d)
 if j%200==0:log('mesh',j)
put('objects',data);log('done',len(data))
