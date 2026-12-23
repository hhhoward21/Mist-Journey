import bpy, os, glob,math
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
for path in [glob.glob('*10*.fbx')[0], 'Running.fbx','Jumping.fbx','Running Jump.fbx','Dwarf Idle.fbx']:
    before=set(bpy.context.scene.objects)
    bpy.ops.wm.fbx_import(filepath=os.path.abspath(path))
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE' and o not in before)
    print(path, 'fps',bpy.context.scene.render.fps,'end',bpy.context.scene.frame_end,rig.name)
    if '10' in path:
        base=rig
        print('Rest',[(b.name,tuple(round(v,4) for v in b.head_local)) for b in list(rig.data.bones)[:7]])
        for i in bpy.data.images:
            if i.packed_file:
                open('work/'+i.name,'wb').write(i.packed_file.data)
    else:
        print('Rest',[(b.name,tuple(round(v,4) for v in b.head_local)) for b in list(rig.data.bones)[:7]])
        print('rest errors',max((b.head_local-base.data.bones[b.name].head_local).length for b in rig.data.bones),max((b.matrix_local.to_quaternion().rotation_difference(base.data.bones[b.name].matrix_local.to_quaternion()).angle) for b in rig.data.bones))
        print('pose1',[(b.name,tuple(round(v,3) for v in b.location),tuple(round(v,3) for v in b.scale)) for b in list(rig.pose.bones)[:5]])
        print('parents',[(b.name,b.parent.name if b.parent else None) for b in list(rig.pose.bones)[:4]])
