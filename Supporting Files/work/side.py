from mathutils import Quaternion
bones=base.pose.bones
walk=next(a for a in clips if a.name=='Walk')
base.animation_data.action=walk
scene.frame_set(1)
print('legs',[(b.name,list(b.head)) for b in bones if 'leg.' in b.name or 'foot.' in b.name])
rest={b.name:b.bone.matrix_local.to_quaternion() for b in bones}
walkposes=[]
for i in range(37):
    f=1+i*31/36
    scene.frame_set(int(f),subframe=f-int(f))
    walkposes.append({b.name:b.rotation_quaternion.copy() for b in bones})
L=.80
def setrot(bone,q):
    parent=bone.parent
    if parent is None:
        bone.rotation_quaternion=rest[bone.name].inverted()@q
    else:
        world=parent.matrix.to_quaternion()@rest[parent.name].inverted()@rest[bone.name]
        bone.rotation_quaternion=world.inverted()@q
def point(bone,start,end):
    q=rest[bone.name]
    axis=q@Vector((0,1,0))
    setrot(bone,axis.rotation_difference((end-start).normalized())@q)
def leg(side,goal,pole,yaw,lift):
    top=bones['upper_leg.'+side]; shin=bones['lower_leg.'+side]; foot=bones['foot.'+side]
    origin=top.head.copy()
    axis=(goal-origin).normalized()
    length=(goal-origin).length
    a,b=top.bone.length,shin.bone.length
    d=min(length,a+b-.0005)
    line=(a*a+d*d-b*b)/(2*d)
    bend=(pole-axis*pole.dot(axis)).normalized()
    knee=origin+axis*line+bend*math.sqrt(max(0,a*a-line*line))
    point(top,origin,knee)
    bpy.context.view_layer.update()
    point(shin,shin.head,goal)
    bpy.context.view_layer.update()
    setrot(foot,Quaternion(Vector((0,0,1)),yaw)@Quaternion(Vector((1,0,0)),-.085*lift)@rest[foot.name])
    bones['toes.'+side].rotation_quaternion=Quaternion()
    bpy.context.view_layer.update()
    return (foot.head-goal).length
for name,direction in [('SideLeft',1),('SideRight',-1)]:
    act=bpy.data.actions.new(name);act.use_fake_user=True
    base.animation_data.action=act
    prev={};miss=0;contact=[]
    for i in range(37):
        f=i+1
        t=i/36
        scene.frame_set(f)
        pose=walkposes[i if direction==1 else (i+18)%36]
        for b in bones:
            b.location=Vector((0,0,0))
            b.rotation_quaternion=pose[b.name].copy()
            if b.name.startswith(('upper_arm','lower_arm')):
                b.rotation_quaternion=walkposes[(i+18)%36][b.name].slerp(walkposes[i][b.name],.72 if direction==1 else .28)
        for name2 in ('root','hips','spine','chest','upperChest','neck','head'):
            bones[name2].rotation_quaternion=Quaternion()
        # Stay low through the wide phase. Lead foot opens the stance; trailing foot closes it.
        wide=(1-math.cos(2*math.pi*t))*.5
        hips=bones['hips']
        target=Vector((direction*.012*math.sin(2*math.pi*t),.035,.874-.068*(wide**2)+.008*math.sin(4*math.pi*t)))
        hips.location=rest['hips'].inverted()@(target-hips.bone.head_local)
        bpy.context.view_layer.update()
        setrot(hips,Quaternion(Vector((0,0,1)),direction*(.11+.07*math.cos(2*math.pi*t)))@rest['hips'])
        bpy.context.view_layer.update()
        setrot(bones['chest'], Quaternion(Vector((0,1,0)),direction*.065)@Quaternion(Vector((1,0,0)),.07)@rest['chest'])
        bpy.context.view_layer.update()
        setrot(bones['head'],Quaternion(Vector((0,0,1)),direction*.16)@rest['head'])
        bpy.context.view_layer.update()
        for side,sign in [('L',1),('R',-1)]:
            leading=sign==direction
            phase=sat((t-(0 if leading else .5))/.46)
            lift=math.sin(math.pi*phase)**2
            x=sign*.071+direction*L*(smooth(phase)-t)
            goal=Vector((x,.038-.027*lift+sign*.014,.096+.083*lift))
            err=leg(side,goal,Vector((sign*.34,-1,0)),sign*.13+direction*.16,lift)
            miss=max(miss,err)
        for b in bones:
            q=b.rotation_quaternion.copy()
            if b.name in prev and prev[b.name].dot(q)<0:q.negate()
            prev[b.name]=q.copy()
            b.rotation_quaternion=q
            b.keyframe_insert(data_path='rotation_quaternion',frame=f)
        hips.keyframe_insert(data_path='location',frame=f)
        bpy.context.view_layer.update()
        body=bpy.data.objects['Body'].evaluated_get(bpy.context.evaluated_depsgraph_get())
        contact.append(min((body.matrix_world@v.co).z for v in body.data.vertices))
        if i%9==0:print(name,f,*(tuple(round(x,3) for x in bones[k].head) for k in ['hips','lower_leg.L','foot.L','lower_leg.R','foot.R']))
    print(name,'target error (m)',miss,'contact height range',min(contact),max(contact))
    for i,z in enumerate(contact):
        scene.frame_set(i+1)
        hips=bones['hips']
        hips.location+=rest['hips'].inverted()@Vector((0,0,-.022-z))
        hips.keyframe_insert(data_path='location',frame=i+1)
    clips.append(act)

