import bpy, glob, os, math
from mathutils import Matrix,Vector
from pathlib import Path
out = Path('UnityMCP/Assets/GameScreen/Resources/Journey').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
def load(path):
    pre=set(scene.objects)
    bpy.ops.wm.fbx_import(filepath=os.path.abspath(path))
    return next(o for o in scene.objects if o.type=='ARMATURE' and o not in pre)
base=load(glob.glob('*10*.fbx')[0])
base.name='JiaHaoRig'
meshes=[o for o in scene.objects if o.type=='MESH']
for m in bpy.data.materials:
    if m.node_tree:
        for n in list(m.node_tree.nodes):
            if n.type=='TEX_IMAGE':m.node_tree.nodes.remove(n)
base.animation_data_create()
for b in base.pose.bones:b.rotation_mode='QUATERNION'
clips=[]
for file,name,start,stop in [('Dwarf Idle','Idle',1,211),('Running','Run',1,20),('Jumping','Leap',24,48),('Running Jump','Bound',1,22)]:
    rig=load(file+'.fbx')
    src=rig.animation_data.action
    act=bpy.data.actions.new(name)
    act.use_fake_user=True
    base.animation_data.action=act
    prev={}
    for frame in range(start,stop+1):
        scene.frame_set(frame)
        hip=rig.matrix_world@rig.pose.bones['hips'].head
        # The motor owns forward travel and the jump arc. Retain stride bob and torso motion.
        delta=Vector((-.145, -.06, 0)) if name=='Idle' else Vector((0,-hip.y,0))
        if name=='Leap':delta+=Vector((.04,0,-max(hip.z-.94,0)))
        if name=='Bound':delta.z=-max(hip.z-.89,0)
        for b in base.pose.bones:
            s=rig.pose.bones[b.name]
            if not b.parent:
                mat=Matrix.Translation(delta) @ rig.matrix_world @ s.matrix @ s.bone.matrix_local.inverted() @ b.bone.matrix_local
                b.matrix_basis=b.bone.matrix_local.inverted() @ mat
                b.keyframe_insert(data_path='location',frame=frame)
            else:
                b.rotation_quaternion=s.matrix_basis.to_quaternion()
                b.location=(0,0,0)
            q=b.rotation_quaternion.normalized()
            if b.name in prev and prev[b.name].dot(q)<0:q.negate()
            prev[b.name]=q.copy()
            b.rotation_quaternion=q
            b.keyframe_insert(data_path='rotation_quaternion',frame=frame)
    bpy.data.objects.remove(rig,do_unlink=True)
    bpy.data.actions.remove(src)
    clips.append(act)
    print(name,act.frame_range[:])
    for f in range(start,stop+1,max(1,(stop-start)//6)):
        scene.frame_set(f)
        dg=bpy.context.evaluated_depsgraph_get()
        body=bpy.data.objects['Body'].evaluated_get(dg)
        print(f,'shoes %.4f'%min((body.matrix_world@v.co).z for v in body.data.vertices),'head',tuple(round(v,3) for v in base.pose.bones['head'].head))
base.animation_data.action=clips[0]
scene.frame_set(1)
scene.frame_start=1
scene.frame_end=211
scene.render.fps=30
print('actions',[(a.name,[s.identifier for s in a.slots]) for a in bpy.data.actions])
bpy.ops.export_scene.fbx(filepath=str(out/'JiaHao.fbx'),object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y', add_leaf_bones=False, use_mesh_modifiers=False,bake_anim=True, bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=.1, use_custom_props=False)
