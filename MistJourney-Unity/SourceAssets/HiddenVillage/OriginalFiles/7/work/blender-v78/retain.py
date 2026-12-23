"""Preserve evaluation of hidden authoring transforms after the last local mesh user is redirected."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
base=read(T/'B-measure.json');plan=read(T/'plan.json');wire=read(T/'wire.json')
assert S['HV_Flora_LOD_Mode']==1
data={};links={}
for name,row in plan['full'].items():
 o=S.objects[name];assert o.data==D.objects[row['names'][0]].data
 group=next(D.node_groups[h['group']]for h in wire.values() if h['variants'][0][0]==name)
 nd=group.nodes.new('GeometryNodeObjectInfo');nd.label='Authoring transform • '+name
 nd.inputs[0].default_value=o;nd.location=(-820,-820);nd.hide=True
 links[name]=(group,nd)
 data[name]=dict(location=list(o.location),scale=list(o.scale),rotation=list(o.rotation_euler))
 group.update_tag()
def verify():
 dg=update();res=[]
 for name,(group,nd) in links.items():
  w=S.objects[name].evaluated_get(dg);h=sha(np.array(w.matrix_world,'f'))
  data[name].update(world=np.array(w.matrix_world).tolist(),equal=h==base['objs'][name][1])
  if not data[name]['equal']:res.append(name)
 return res
miss=verify();log('authoring transforms',len(miss))
for name in miss:
 group,nd=links[name];original=next(n for n in group.nodes if n.type=='OBJECT_INFO' and n.inputs[0].default_value and n.inputs[0].default_value.name==plan['full'][name]['names'][0])
 gate=group.nodes.new('GeometryNodeSwitch');gate.input_type='GEOMETRY';gate.label='L0 • linked / local authoring reference';gate.location=original.location.copy();original.location.x-=220
 for link in list(original.outputs['Geometry'].links):
  to=link.to_socket;group.links.remove(link);group.links.new(gate.outputs[0],to)
 group.links.new(original.outputs['Geometry'],gate.inputs[1]);group.links.new(nd.outputs['Geometry'],gate.inputs[2])
 gate.inputs[0].default_value=False;group.update_tag()
assert not verify(),data
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str((E/'Hidden_Village_Scene_Light.blend').resolve()),relative_remap=False,compress=True)
write(T/'anchors.json',data)
