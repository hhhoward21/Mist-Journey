import bpy,glob,os,json
from pathlib import Path
all_data={}
for f in sorted(glob.glob("*.fbx")):
    if "10" in f:continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=os.path.abspath(f))
    o=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    fps=bpy.context.scene.render.fps
    action=o.animation_data.action
    start,end=map(int,action.frame_range)
    print(f,o.name,len(o.data.bones),start,end,fps)
    records=[]
    for i in range(start,end+1):
        bpy.context.scene.frame_set(i)
        def coord(n,tail=False):
            bone=o.pose.bones[n]
            vec=o.matrix_world@(bone.tail if tail else bone.head)
            return [round(x,4) for x in [vec.x,-vec.y,vec.z]]
        d={n:coord(n) for n in ['hips','head','foot.L','foot.R','toes.L','toes.R','hand.L','hand.R']}
        records.append(d)
    all_data[f]=records
    ix=list(range(0,len(records),max(3,len(records)//6)))+[len(records)-1]
    for i in sorted(set(ix)):
        d=records[i];print('%3d'%(i+1),'  '.join(' '.join('%5.2f'%k for k in d[n]) for n in ['hips','toes.L','toes.R']), ' H%.2f'%d['head'][2])
Path('work/paths.json').write_text(json.dumps(all_data))

