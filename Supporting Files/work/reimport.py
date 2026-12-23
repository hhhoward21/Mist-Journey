import bpy,os
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=os.path.abspath('UnityMCP/Assets/GameScreen/Resources/Journey/JiaHao.fbx'))
print('ACTIONS',[(a.name,a.frame_range[:]) for a in bpy.data.actions])
print('OBJECTS',[(o.name,len(o.modifiers),tuple(round(v,2) for v in o.dimensions),[m.name for m in o.data.materials] if o.type=='MESH' else []) for o in bpy.context.scene.objects])
