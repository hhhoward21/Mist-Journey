"""Native fields. No Python evaluation needed after save."""
from setup44e import *
def node(g,t,x,y,label=''):
 o=g.nodes.new(t);o.location=(x,y);o.label=label
 return o
def connect(g,src,s):
 if isinstance(src,b.types.NodeSocket):g.links.new(src,s)
 else:s.default_value=src
def mathnode(g,op,x,y,a,b0):
 n=node(g,'ShaderNodeMath',x,y);n.operation=op
 connect(g,a,n.inputs[0]);connect(g,b0,n.inputs[1]);return n.outputs[0]
def tier():
 g=D.node_groups.new('HV E1 • Flora distances','GeometryNodeTree')
 for name,tp in [('Near m','Float'),('Far m','Float'),('Fixed index','Int')]:
  s=g.interface.new_socket(name=name,in_out='INPUT',socket_type='NodeSocket'+tp)
  if tp=='Int':s.default_value=-1
 for v in ['LOD0','LOD1','LOD2']:g.interface.new_socket(name=v,in_out='OUTPUT',socket_type='NodeSocketBool')
 ing=node(g,'NodeGroupInput',-760,-470);out=node(g,'NodeGroupOutput',1160,170)
 cam=node(g,'GeometryNodeInputActiveCamera',-1320,560)
 info=node(g,'GeometryNodeObjectInfo',-1100,550,'Local space');info.transform_space='RELATIVE'
 connect(g,cam.outputs[0],info.inputs[0])
 pt=node(g,'GeometryNodeInputPosition',-1100,260)
 dst=node(g,'ShaderNodeVectorMath',-850,470);dst.operation='DISTANCE'
 for i,k in enumerate([info.outputs['Location'],pt.outputs[0]]):connect(g,k,dst.inputs[i])
 mode=node(g,'ShaderNodeValue',-870,130,'HV_Flora_LOD_Mode').outputs[0]
 mode.default_value=0;d=mode.driver_add('default_value').driver;d.type='AVERAGE';v=d.variables.new();v.type='SINGLE_PROP';v.name='mode'
 t=v.targets[0];t.id_type='SCENE';t.id=S;t.data_path='["HV_Flora_LOD_Mode"]'
 dist=mathnode(g,'MULTIPLY',-570,420,dst.outputs['Value'],mode)
 ix=node(g,'GeometryNodeInputIndex',-770,-215)
 allowed=mathnode(g,'COMPARE',-500,-230,ix.outputs[0],ing.outputs['Fixed index'])
 allowed.node.inputs[2].default_value=.1
 enabled=mathnode(g,'SUBTRACT',-290,-195,1.,allowed)
 dist=mathnode(g,'MULTIPLY',-50,420,dist,enabled)
 # Fixed spatial staggering. Sibling leaves sharing a root switch together without alpha overdraw.
 noise=node(g,'ShaderNodeTexWhiteNoise',-540,80);noise.noise_dimensions='3D';connect(g,pt.outputs[0],noise.inputs['Vector'])
 u=mathnode(g,'SUBTRACT',-300,40,noise.outputs['Value'],.5)
 masks=[]
 for k,band in enumerate([4.,10.]):
  y=-70-k*230
  delta=mathnode(g,'MULTIPLY',-60,y,u,band)
  limit=mathnode(g,'ADD',155,y,ing.outputs[k],delta)
  masks.append(mathnode(g,'LESS_THAN',390,y,dist,limit))
 mid=mathnode(g,'SUBTRACT',710,50,masks[1],masks[0])
 far=mathnode(g,'SUBTRACT',710,-160,1.,masks[1])
 for i,a in enumerate([masks[0],mid,far]):connect(g,a,out.inputs[i])
 return g
def wrap(g,original,selector,targets,branch):
 # Preserve original selection, transforms and prototype-space semantics.
 info=original.inputs['Instance'].links[0].from_node
 assert info.type=='OBJECT_INFO' and not original.inputs['Pick Instance'].default_value
 ends=[l.to_socket for l in original.outputs[0].links]
 for link in list(original.outputs[0].links):g.links.remove(link)
 sel=original.inputs['Selection'];old=sel.links[0].from_socket if sel.links else None
 assert old or sel.default_value
 if sel.links:g.links.remove(sel.links[0])
 x=original.location.x;y=original.location.y
 frame=node(g,'NodeFrame',x+250,y,'HV E1 • Medium / distant views '+str(branch+1));frame.use_custom_color=True;frame.color=(.12,.22,.19)
 join=node(g,'GeometryNodeJoinGeometry',x+1260,y)
 for j,target in enumerate(targets):
  if j==0:
   p=original
   if target:info.inputs[0].default_value=target
  else:
   p=node(g,'GeometryNodeInstanceOnPoints',x+980,y-(j-1)*520,'L'+str(j));p.parent=frame
   for s in ['Points','Rotation','Scale']:
    source=original.inputs[s]
    connect(g,source.links[0].from_socket if source.links else source.default_value,p.inputs[s])
   obj=node(g,'GeometryNodeObjectInfo',x+710,y-120-(j-1)*520,'L'+str(j)+' • '+target.name[:22]);obj.parent=frame
   obj.transform_space=info.transform_space;obj.inputs['As Instance'].default_value=info.inputs['As Instance'].default_value
   obj.inputs[0].default_value=target;geo=obj.outputs['Geometry']
   if targets[0] is None:
    # Use the live source material for any shader that refers back to the current scene.
    master=g['sourceName'] if 'sourceName' in g else ''
    if master:
     for i,m in enumerate(D.objects[master].data.materials):
      if not m.node_tree or not (m.node_tree.animation_data or any(nd.type=='GROUP' for nd in m.node_tree.nodes)):continue
      replace=node(g,'GeometryNodeReplaceMaterial',x+885,y-(j-1)*520-310,'Live • '+m.name[:16]);replace.parent=frame
      connect(g,geo,replace.inputs[0]);replace.inputs[1].default_value=target.data.materials[i];replace.inputs[2].default_value=m
      geo=replace.outputs[0]
   connect(g,geo,p.inputs['Instance'])
  branchSel=selector.outputs[j]
  if old:branchSel=mathnode(g,'MULTIPLY',x+285,y-205*j,old,branchSel)
  connect(g,branchSel,p.inputs['Selection']);connect(g,p.outputs[0],join.inputs[0])
 for end in ends:
  end.node.location.x=max(end.node.location.x,x+1490)
  connect(g,join.outputs[0],end)
