"""Read the disabled-for-render HV44 rain contact mesh. No scene changes are saved."""
import bpy,numpy as np,json
from pathlib import Path
src=Path(__file__).resolve().parent; root=src.parents[1]
fx=json.loads((root/'HV_Assembled/E2/Streaming/Dynamic_FX_Emitters.json').read_text(encoding='utf8'))
info=fx['rainContact']['object']
lib=src/'Blender/lib'/(info['lib']+'.blend')
with bpy.data.libraries.load(str(lib),link=True) as (a,b):
    assert info['name'] in a.objects
    b.objects=[info['name']]
o=b.objects[0];m=o.data
assert np.allclose(np.array(o.matrix_world),np.array(info['mat']),atol=1e-6)
m.calc_loop_triangles();n=len(m.vertices);t=len(m.loop_triangles)
print('TRACE original contact',o.name,n,t,flush=True)
v=np.empty(n*3,dtype='<f4');idx=np.empty(t*3,dtype='<i4')
m.vertices.foreach_get('co',v);m.loop_triangles.foreach_get('vertices',idx)
xyz=v.reshape(-1,3)[:,[0,2,1]];xyz[:,0]*=-1;xyz[:,2]*=-1
print('TRACE bounds',xyz.min(0),xyz.max(0),flush=True)
out=root.parent/'HiddenVillageAudit'
xyz.tofile(out/'HV44.xyz');idx.tofile(out/'HV44.tri')
