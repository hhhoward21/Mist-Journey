import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
assert filehash(D.filepath)==read(T/'inputs.json')['master']
hosts=catalog();print(collections.Counter(r['kind']for r in hosts.values()))
mp={v['asset']:v for v in rows('LOD.csv')};report={};pre={};sources={};mats=set();ds=set()
for name,row in hosts.items():
 o=D.objects[name];md=o.modifiers[0];g=md.node_group
 origins=[nd.inputs[0].default_value.name for nd in g.nodes if nd.type=='OBJECT_INFO' and nd.inputs[0].default_value is not None]
 if row['kind']=='derived':
  assert g.name=='GN_InstanceScatter', (name,g.name)
  origins=[md['Socket_2'].name]
 assert origins and set(row['active']).issubset(origins),(name,row,origins)
 row['matrix']=np.array(o.matrix_world).tolist()
 if not np.array_equal(np.array(o.matrix_world),np.eye(4)):print('transform',name,row['matrix'],flush=True)
 row['prototypes']=origins
 if row['kind']=='C':
  assert len(origins)==1
  pn=origins[0];r=mp[pn]
  assert g.users==1,(g.name,g.users)
  gso=D.objects[pn];views=[D.objects[r['L%d_object'%j]]for j in range(3)]
  assert sourceSig(gso.data)==sourceSig(views[0].data)
  assert not gso.library and not gso.data.library
  pre[pn]=dict(names=[v.name for v in views],sha=sourceSig(gso.data),L2=r['L2_method'],aliases=gso.data.users,users=sorted(v.name for v in D.user_map(subset=[gso])[gso]))
  continue
 for pn in origins:
  obj=D.objects[pn];m=obj.data
  assert list(m.materials)==[s.material for s in obj.material_slots] and not obj.modifiers
  if not np.array_equal(np.array(obj.matrix_world),np.eye(4)): print('origin',pn,np.array(obj.matrix_world).ravel())
  key=m.name;ds.add(m);mats.update(m.materials)
  u=sources.setdefault(key,dict(id=len(sources)+1,names=[],hosts=[],tri=len(m.loop_triangles),v=len(m.vertices),sig=sourceSig(m),slots=[s.name for s in m.materials],bush=('tea' in name or 'WildAzalea_Stems'==name)))
  if pn not in u['names']:u['names'].append(pn)
  if name not in u['hosts']:u['hosts'].append(name)
  if 'tea hedge' in name or 'Brookside tea'in name:
   print('tea',name,np.array(obj.bound_box).min(0),np.array(obj.bound_box).max(0),raw(o.data.vertices,'co',3).reshape(-1,3)[:8].tolist()[:3],attr(o.data.attributes['scale']).reshape(-1,3)[:2],flush=True)
assert len(pre)==17
for k,u in sources.items():
 print('proto',u['id'],u['names'],u['tri'],u['bush'],flush=True)
print('C',[(n,p['aliases'])for n,p in pre.items()])
print('MAT',[(m.name,[(n.type)for n in m.node_tree.nodes if n.type=='GROUP']) for m in mats][:6])
print('before disk',len(ds))
hs=read(T/'inputs.json');report=dict(hosts=hosts,full=pre,derived=sources,cameras=['b4-01-grand-aqueduct-hero','b3-01-giant-rimwood-forest','b2-09-lake-estuary','b4-03-village-center-roofs','b3-11-western-sakura-avenue','E1 Tea garden survey','b3-05-south-meadow-wildflowers'],tea=dict(eye=[116,312,13],look=[196,363,4],lens=33))
write(T/'plan.json',report)
print('linked mats',len(mats),sum(bool(m.library)for m in mats))
for m in ds:
 v=raw(m.vertices,'co',3).reshape(-1,3);f=raw(m.loop_triangles,'vertices',3,'i').reshape(-1,3);mat=raw(m.loop_triangles,'material_index',1,'i')
 np.savez(T/('raw%02d.npz'%sources[m.name]['id']),v=v,f=f,mat=mat)
print('done',flush=True)
