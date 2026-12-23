import bpy, os, glob
for path in [glob.glob('*10*.fbx')[0], 'Running.fbx','Jumping.fbx','Running Jump.fbx','Dwarf Idle.fbx']:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=os.path.abspath(path))
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    print(path, list(rig.scale),list(rig.rotation_euler))
    if '10' in path:
        print('head, feet, toes in world',[(x,tuple(round(v,3) for v in rig.matrix_world@rig.pose.bones[x].head)) for x in ('head','foot.L','toes.L','eye.R')])
        for o in bpy.context.scene.objects:
            if o.type=='MESH':
                print(o.name, tuple(round(min((o.matrix_world@v.co)[i] for v in o.data.vertices),3) for i in range(3)),tuple(round(max((o.matrix_world@v.co)[i] for v in o.data.vertices),3) for i in range(3)))
        continue
    fr=round(bpy.data.actions[0].frame_range[1])
    for f in sorted(set(list(range(1,fr+1,max(1,fr//12)))+[fr])):
        bpy.context.scene.frame_set(f)
        print(f,*(tuple(round(v,2) for v in rig.matrix_world@rig.pose.bones[x].head) for x in ('hips','foot.L','foot.R')),tuple(round(v,2) for v in rig.location))
