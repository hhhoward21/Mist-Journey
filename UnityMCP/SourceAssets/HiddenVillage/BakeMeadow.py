"""Headless extraction. No source .blend file is ever saved."""
from pathlib import Path
import bpy,json,math,sys
src=Path(__file__).resolve().parent
root=src.parents[1]
lib=src/'Blender/Hidden_Village_Scene_Light.blend'
sc=bpy.context.scene
with bpy.data.libraries.load(str(lib),link=False) as (available,loaded):
    names=[name for name in available.objects if name.startswith('Meadow') and 'CampusGround' in name]
    print('TRACE meadow',names,[n for n in available.objects if 'eadow' in n or 'Turf' in n][:8],flush=True)
    assert len(names)==1
    loaded.objects=names
obj=loaded.objects[0];sc.collection.objects.link(obj)
mod=next(m for m in obj.modifiers if m.type=='NODES')
gn=mod.node_group.copy()
mod.node_group=gn;mod.show_viewport=True
gn.animation_data_clear()
nodes=gn.nodes;links=gn.links
import numpy as np,hashlib,struct,time
# Evaluate only the authored meadow carrier. Keep the original noise, raycast,
# four hard mask samples and eight terrain edge samples. No instantiated meshes.
# A static point cache replaces the moving camera's initial cull; the runtime
# applies density, camera frustum, tuft choice and size at the actual player.
out=root.parent/'HiddenVillageAudit/MeadowCache'
out.mkdir(parents=True,exist_ok=True)
world=root/'HV_Assembled'
srcdata=json.loads((world/'E2/Streaming/Grass_System_Data.json').read_text(encoding='utf8'))
table=json.loads((world/'E3_Binary/Global_String_and_Family_Table.json').read_text(encoding='utf8'))
assert list(obj.matrix_world.translation)==[0,0,0]
assert len(obj.data.vertices)==srcdata['source']['verts']
im=nodes['Image Texture'].inputs[0].default_value
assert hashlib.sha256(Path(bpy.path.abspath(im.filepath,library=im.library)).read_bytes()).hexdigest()==srcdata['mask']['sha256']
for name in ('Object Info','Object Info.002'):
    ref=nodes[name].inputs[0].default_value
    if ref.name not in sc.objects:sc.collection.objects.link(ref)
    print('TRACE surface',ref.name,len(ref.data.polygons),flush=True)
for name in ('Collection Info','Collection Info.001'):
    print("TRACE grass collection",name,[(o.name,list(o.location))for o in nodes[name].inputs[0].default_value.objects],flush=True)
def unplug(sock):
    for l in list(sock.links):links.remove(l)
def port(n,name):return next(s for s in n.inputs if s.enabled and s.name==name)
def put(geometry,attr,typ,field=None,value=None):
    new=nodes.new('GeometryNodeStoreNamedAttribute')
    new.domain='POINT';new.data_type=typ
    links.new(geometry,new.inputs['Geometry'])
    new.inputs['Name'].default_value=attr
    if field is None:port(new,'Value').default_value=value
    else:links.new(field,port(new,'Value'))
    return new.outputs['Geometry']
scatter=nodes['Distribute Points on Faces']
sel=port(scatter,'Selection');den=port(scatter,'Density')
unplug(sel);unplug(den);den.default_value=6.0
# Preserve camera-independent mask tests and discard occluded surfaces.
cut=nodes['Math.026']
for l in list(cut.inputs[1].links):links.remove(l)
cut.inputs[1].default_value=1.
assert cut.inputs[0].links[0].from_node.name=="Math.018"
idnode=nodes.new('GeometryNodeInputID')
cloud=nodes['Delete Geometry'].outputs[0]
for attr,nd in [('angle','Random Value'),('size','Random Value.001'),('detail','Random Value.002'),('edge','Map Range.011')]:
    cloud=put(cloud,attr,'FLOAT',next(s for s in nodes[nd].outputs if s.enabled))
cloud=put(cloud,'scatter_id','INT',idnode.outputs[0])
verts=nodes.new('GeometryNodePointsToVertices')
links.new(cloud,verts.inputs['Points'])
target=next(s for s in nodes['Group Output'].inputs if s.type=='GEOMETRY')
unplug(target);links.new(verts.outputs[0],target)
# Divide by face-centre X before distribution. Mesh topology, original face
# indices and seed remain unchanged. A face belongs to exactly one strip.
separate=nodes.new('ShaderNodeSeparateXYZ')
links.new(nodes['Position'].outputs[0],separate.inputs[0])
lo=nodes.new('FunctionNodeCompare');lo.data_type='FLOAT';lo.operation='GREATER_EQUAL'
hi=nodes.new('FunctionNodeCompare');hi.data_type='FLOAT';hi.operation='LESS_THAN'
for n in [lo,hi]:links.new(separate.outputs[0],port(n,'A'))
both=nodes.new('FunctionNodeBooleanMath');both.operation='AND'
links.new(lo.outputs[0],both.inputs[0]);links.new(hi.outputs[0],both.inputs[1]);links.new(both.outputs[0],sel)
cache={k:0 for k in table['cells']};unknown={}
for k in cache:(out/(k+".raw")).write_bytes(b'')
start=time.time()
driver=bpy.context.evaluated_depsgraph_get()
bins=[-10000,-768,-512,-256,0,256,512,768,10000]
for a,b in zip(bins,bins[1:]):
    port(lo,'B').default_value=float(a);port(hi,'B').default_value=float(b)
    gn.update_tag();obj.update_tag();driver.update()
    ev=obj.evaluated_get(driver);me=ev.data
    n=len(me.vertices);print('TRACE strip',a,b,n,'elapsed',round(time.time()-start,1),flush=True)
    if not n:continue
    xyz=np.empty(n*3,dtype=np.float32);me.vertices.foreach_get('co',xyz);xyz=xyz.reshape(-1,3)
    values=np.empty((n,8),dtype='<f4')
    values[:,0]=-xyz[:,0];values[:,1]=xyz[:,2];values[:,2]=-xyz[:,1]
    t=np.empty(n,dtype=np.float32)
    for j,name in enumerate(['angle','size','detail','edge'],3):
        me.attributes[name].data.foreach_get('value',t);values[:,j]=t
    keys=np.empty(n,dtype=np.int32);me.attributes['scatter_id'].data.foreach_get('value',keys)
    values[:,7].view(np.int32)[:]=keys
    assert np.isfinite(values[:,:7]).all() and np.min(values[:,4])>=.799 and np.max(values[:,4])<=1.251
    tiles=np.floor(xyz[:,:2]/128).astype(np.int32);idx=(tiles[:,0]+512)*2048+tiles[:,1]+512
    order=np.argsort(idx,kind='stable');ids,first=np.unique(idx[order],return_index=True)
    for j,i in enumerate(ids):
        x,z=int(i//2048-512),int(i%2048-512);key=f'{x}_{z}';s=first[j];e=first[j+1]if j+1<len(first) else n
        if key not in cache:unknown[key]=unknown.get(key,0)+int(e-s);continue
        with (out/(key+'.raw')).open('ab')as f:f.write(values[order[s:e]].tobytes())
        cache[key]+=int(e-s)
    del values,xyz,t,keys,tiles,idx,order
assert sum(cache.values())>0
print("TRACE outside",unknown,flush=True)
manifest={'source':srcdata['source']['name'],'cells':{},'count':sum(cache.values()),'outside':unknown,'format':1,'density':6}
for key,count in cache.items():
    x,z=(int(s)for s in key.split('_'))
    rows=np.fromfile(out/(key+'.raw'),dtype='<f4').reshape(-1,8)
    assert len(rows)==count
    tile=(np.floor(-rows[:,0]/16).astype(np.int32)%8)*8+np.floor(-rows[:,2]/16).astype(np.int32)%8
    rows=rows[np.argsort(tile,kind='stable')]
    body=struct.pack('<4siii',b'HVG1',x,z,count)+rows.tobytes()
    (out/(key+'.hvgrass')).write_bytes(body)
    manifest['cells'][key]={'count':count,'sha256':hashlib.sha256(body).hexdigest()}
(out/'Meadow.json').write_text(json.dumps(manifest,ensure_ascii=False),encoding='utf8')
print('TRACE done',sum(cache.values()),len(cache),flush=True)
