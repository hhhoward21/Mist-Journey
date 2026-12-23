"""Wire only catalogued hosts in memory, then require full geometry / matrix validation before removing redundant Mesh IDs."""
import sys,runpy
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from tier import *
assert filehash(D.filepath)==read(T/'inputs.json')['master']
plan=read(T/'plan.json');B=read(T/'B-measure.json');bank=read(T/'bank.json')
assert not bank['fail']
assert sys.argv[-1]=='Pre'
path=(E/'lib/Hidden_Village_Derived_LOD.blend').resolve()
with D.libraries.load(str(path),link=True,relative=True) as (src,dst):
 dst.objects=src.objects
objects={ob.name:ob for ob in dst.objects}
assert len(objects)==2*len(bank['entries'])
lib=next(iter(objects.values())).library
lib.filepath='//lib/Hidden_Village_Derived_LOD.blend'
log('loaded library',len(objects),lib.filepath)
for row in bank['entries'].values():
 for r in row['levels']:
  o=objects[r['name']];assert o.library==lib and sourceSig(o.data)==r['sig'],o.name
prop='HV_Flora_LOD_Mode'
S[prop]=0
S.id_properties_ui(prop).update(min=0,max=1,soft_min=0,soft_max=1,description='0 • Force LOD0, 1 • Active camera / automatic. New non-tree hosts only.')
control=tier();record={};remove=[]
for name,h in plan['hosts'].items():
 o=D.objects[name];md=o.modifiers[0]
 assert not o.library
 if h['kind']=='derived':
  assert md.node_group.name=='GN_InstanceScatter'
  orig=md['Socket_2'];md.node_group=md.node_group.copy();md.node_group.name='HV E1 • '+name
  md['Socket_2']=orig
 g=md.node_group
 assert not g.library and g.users==1,(name,g.users)
 old=[n for n in g.nodes if n.type=='INSTANCE_ON_POINTS']
 assert len(old)==len(h['prototypes'])
 choice=node(g,'GeometryNodeGroup',old[0].location.x-220,old[0].location.y+250,'Camera • 0 / 1 / 2')
 choice.node_tree=control;choice.width=190
 bush='tea'in name or 'WildAzalea' in name or 'bush'in h['prototypes'][0]
 near,far=(40,120)if bush else (28,85)
 if h['kind']=='C' and 'planes'in plan['full'][h['prototypes'][0]]['L2']:far=210 if bush else 175
 choice.inputs[0].default_value=near;choice.inputs[1].default_value=far
 choice.inputs[2].default_value=2237 if name=='BroadleafPlantain_Stems' else -1
 matrix=np.array(o.matrix_world)
 assert np.allclose(matrix[:3,:3].T@matrix[:3,:3],np.eye(3),atol=1.e-6)
 rec=record[name]=dict(kind=h['kind'],near=near,far=far,pin=choice.inputs[2].default_value,variants=[],group=g.name)
 for idx,q in enumerate(old):
  original=q.inputs['Instance'].links[0].from_node.inputs['Object'].default_value if h['kind']!='derived' else md['Socket_2']
  pn=original.name
  if h['kind']=='C':
   row=plan['full'][pn];targets=[D.objects[n]for n in row['names']]
   assert sourceSig(original.data)==sourceSig(targets[0].data)==row['sha']
   assert all(t.library and t.library.filepath.endswith('Nature_Bank.blend') for t in targets)
   assert [s.material.name for s in original.material_slots]==[s.material.name for s in targets[0].material_slots]
  else:
   row=bank['entries'][original.data.name];targets=[None]+[objects[v['name']] for v in row['levels']]
   assert pn in row['prototype'] and sourceSig(original.data)==row['srcSig']
  rec['variants'].append([pn]+[v.name if v else pn for v in targets])
  if h['kind']=='derived':g['sourceName']=pn
  wrap(g,q,choice,targets,idx)
 for n in g.nodes:
  if n.type=='GROUP_OUTPUT':n.location.x=max(n.location.x,old[0].location.x+1760)
 md.node_group.update_tag();o.update_tag()
write(T/'wire.json',record)
dg=setmode('F');log('pre-delete Force',control.nodes.get('Value').outputs[0].default_value)
runpy.run_path(str(P/'measure44.py'),run_name='__main__')
pre=read(T/'Pre-measure.json')
for k in ['objs','ins','ev','weather','order']:
 diffs=[n for n in set(pre[k])|set(B[k]) if pre[k].get(n)!=B[k].get(n)]
 log('preclean differences',k,len(diffs),diffs[:6]);assert not diffs,k
for name,row in plan['full'].items():
 old=D.objects[name];m=old.data;new=D.objects[row['names'][0]]
 refs=D.user_map(subset=[old,m]);users=refs[old]
 assert users and all(isinstance(x,b.types.Collection)for x in users),(name,[q.name for q in users])
 assert refs[m]=={old} and m.users==1
 assert sourceSig(m)==sourceSig(new.data)
 remove.append(dict(object=name,before=m.name,after=new.data.name,collections=sorted(q.name for q in users),triangles=len(m.loop_triangles)))
 old.data=new.data;assert not m.users;D.meshes.remove(m)
write(T/'cleaned.json',remove)
setmode('A')
log('auto',control.nodes.get('Value').outputs[0].default_value)
assert S[prop]==1 and len(S.objects)==2312
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str((E/'Hidden_Village_Scene_Light.blend').resolve()),relative_remap=False,compress=True)
log('SAVED',D.filepath)
