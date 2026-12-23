exec(open('work/bake.py',encoding='utf-8-sig').read().split('clips=[]')[0])
import json
curves={}
clips=[]
def sat(x):return max(0.0,min(1.0,x))
def smooth(x):
    x=sat(x)
    return x*x*(3-2*x)
for file,name,start,stop in [('Dwarf Idle','Idle',1,211),('Running','Run',1,20),('Jumping','Leap',24,48),('Running Jump','Bound',1,22),('Walking','Walk',1,32),('Front Flip','ForwardRoll',1,51),('Backflip','BackFlip',1,66),('Push Up','PushUp',1,47),('Flair','Flair',1,31),('Moonwalk (1)','Glide',1,32)]:
    rig=load(file+'.fbx')
    src=rig.animation_data.action
    act=bpy.data.actions.new(name); act.use_fake_user=True
    base.animation_data.action=act
    prev={}
    offsets=[]
    lift=[]
    for frame in range(start,stop+1):
        scene.frame_set(frame)
        hip=rig.matrix_world@rig.pose.bones['hips'].head
        t=(frame-start)/(stop-start)
        if frame==start:first=hip.copy()
        delta=Vector((0,0,0))
        z=h=0.
        if name=='Idle':delta=Vector((-.145,-.06,0))
        if name=='Run':
            delta.y=t*3.4443
        if name=='Walk':
            delta.x=-.012
        if name=='Leap':
            delta+=Vector((.04,0,-max(hip.z-.94,0)))
        if name=='Bound':
            delta.y=t*3.105
            delta.z=-max(hip.z-.89,0)
        if name=='ForwardRoll':
            z=first.y-hip.y
            # Separate the controller arc from the somersault pose, keeping the original height.
            h=max(0,hip.z-.94)*smooth((frame-15)/3)*smooth((44-frame)/3)
            delta+=Vector((0,z,-h))
        if name=='BackFlip':
            # The source is a stationary tuck. Displace only between take-off and touchdown.
            z=-1.1*sat((frame-20)/20)
            h=max(0,hip.z-.92)*smooth((frame-20)/3)*smooth((41-frame)/3)
            delta.z=-h
        if name=='Flair':delta.y=-.19
        offsets.append(round(z,5));lift.append(round(h,5))
        for b in base.pose.bones:
            s=rig.pose.bones[b.name]
            if b.name=='root':
                b.matrix_basis=Matrix.Identity(4)
            elif b.name=='hips':
                target=Matrix.Translation(delta) @ rig.matrix_world @ s.matrix @ s.bone.matrix_local.inverted() @ b.bone.matrix_local
                b.matrix_basis=b.bone.matrix_local.inverted()@target
                b.keyframe_insert(data_path='location',frame=frame)
            else:
                b.rotation_quaternion=s.matrix_basis.to_quaternion()
                b.location=(0,0,0)
            q=b.rotation_quaternion.normalized()
            if b.name in prev and prev[b.name].dot(q)<0:q.negate()
            prev[b.name]=q.copy()
            b.rotation_quaternion=q
            b.keyframe_insert(data_path='rotation_quaternion',frame=frame)
    if name in ['ForwardRoll','BackFlip']:
        curves[name]={'distance':offsets,'lift':lift}
    bpy.data.objects.remove(rig,do_unlink=True)
    bpy.data.actions.remove(src)
    clips.append(act)
    # Contact correction uses deformed vertices, since the soles sit below the toe joints.
    raw=[]
    for f in range(start,stop+1):
        scene.frame_set(f)
        body=bpy.data.objects['Body'].evaluated_get(bpy.context.evaluated_depsgraph_get())
        raw.append(min((body.matrix_world@v.co).z for v in body.data.vertices))
    for f,z0 in enumerate(raw,start):
        scene.frame_set(f)
        grounded=name in ('Idle','Walk','PushUp','Flair','Glide')
        if name=='Run':grounded=f<=1 or 6<=f<=10 or f>=16
        if name=='ForwardRoll':grounded=f<=2 or 13<=f<=15 or f>=43
        if name=='BackFlip':grounded=f<=20 or f>=41
        if name=='Leap':grounded=f<=26 or f>=43
        if name=='Bound':grounded=f==1 or f>=20
        if grounded or z0+lift[f-start]<-.024:
            dz=(-.022-z0-lift[f-start])
            b=base.pose.bones['hips']
            b.location+=b.bone.matrix_local.to_3x3().inverted()@Vector((0,0,dz))
            b.keyframe_insert(data_path='location',frame=f)
    print(name,'frames',len(raw),'min,max',round(min(raw),3),round(max(raw),3),'z travel',offsets[-1],'sample head',tuple(round(v,3) for v in base.pose.bones['head'].head))
(out/'ActionTravel.json').write_text(json.dumps(curves,indent=1))
exec('base.animation_data.action=clips[0]'+open('work/bake.py',encoding='utf-8-sig').read().split('base.animation_data.action=clips[0]')[1].replace('bake_anim_simplify_factor=.1','bake_anim_simplify_factor=.01'))

