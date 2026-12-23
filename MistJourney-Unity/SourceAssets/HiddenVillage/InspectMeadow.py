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

for n in nodes:
    if n.bl_idname in ('GeometryNodeObjectInfo','GeometryNodeCollectionInfo','GeometryNodeDistributePointsOnFaces','GeometryNodeRaycast','GeometryNodeImageTexture','GeometryNodeInstanceOnPoints') or n.name.startswith(('Map Range.0','Math.04','Math.05')):
        if n.bl_idname=='GeometryNodeImageTexture' and n.name!='Image Texture':continue
        print('TRACE',n.name,getattr(n,'distribute_method',''),getattr(n,'interpolation_type',''), [(i.name, i.links[0].from_node.name if i.links else str(getattr(i,'default_value',None))[:48])for i in n.inputs if i.enabled][:10],flush=True)
        if n.bl_idname=='GeometryNodeCollectionInfo':print("TRACE Tufts",[(o.name,len(o.data.vertices))for o in n.inputs[0].default_value.objects])
        if n.bl_idname=='GeometryNodeImageTexture':
            im=n.inputs[0].default_value;print("TRACE IMAGE",im.filepath,im.size[:])
print('TRACE',obj.name,len(obj.data.vertices),list(obj.matrix_world.translation),len(bpy.data.objects))
