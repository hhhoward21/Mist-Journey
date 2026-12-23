import bpy, os, glob
for path in [glob.glob('*10*.fbx')[0], 'Running.fbx','Jumping.fbx','Running Jump.fbx','Dwarf Idle.fbx']:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=os.path.abspath(path))
    print(path)
    for o in bpy.context.scene.objects:
        print(o.name,o.type,tuple(round(v,4) for v in o.dimensions),tuple(round(v,4) for v in o.location))
        if o.type=='ARMATURE':
            print([b.name for b in o.data.bones][:78 if '10' in path else 13])
        if o.type=='MESH':
            print('mesh',len(o.data.vertices),len(o.vertex_groups),[m.name if m else None for m in o.data.materials],list(o.data.uv_layers.keys()),list(o.data.color_attributes.keys()))
    print('anims',[(a.name,list(a.frame_range)) for a in bpy.data.actions])
    print('images',[(i.name,list(i.size),bool(i.packed_file)) for i in bpy.data.images])
