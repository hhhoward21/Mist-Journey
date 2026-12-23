import json
from pathlib import Path
a=Path("UnityMCP/Assets/GameScreen/Resources/Journey/ActionTravel.json")
curves=json.loads(a.read_text())
data=json.load(open('work/paths.json'))
for name,file,sign in [('Glide','Moonwalk (1).fbx',-1),('Walk','Walking.fbx',1)]:
    rows=data[file]
    velocity=[]
    for p,q in zip(rows,rows[1:]):
        def foot(side):return (p['toes.'+side][1]-q['toes.'+side][1])*sign
        step=max(0,foot("L"),foot("R"))
        if sign==1: step=min(.059,max(.051,step))
        velocity.append(step*sign)
    # Periodic low-pass filter across the seam. The integral is unchanged.
    dist=[0.]
    for i in range(len(velocity)):
        dist.append(dist[-1]+sum(velocity[(i+j)%len(velocity)]*w for j,w in zip(range(-2,3),[1,2,3,2,1]))/9)
    curves[name]={'distance':[round(x,5) for x in dist]}
    print(name,dist[-1])
a.write_text(json.dumps(curves,indent=1))

