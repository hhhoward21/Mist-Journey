import bpy, json, csv
from pathlib import Path
root=Path.cwd()/'UnityMCP'
out=Path(__file__).resolve().parent
base=root/'SourceAssets/HiddenVillage/Blender'
spec=json.loads((root/'HV_Assembled/E2/Materials/Material_Rebuild_Spec.json').read_text('utf8'))['materials']
files=sorted(base.rglob('*.blend'))
with bpy.data.libraries.load(str(base/'Hidden_Village_Scene_Light.blend'),link=True) as (avail,req):
    req.objects=avail.objects[:]
    req.collections=avail.collections[:]
    req.scenes=avail.scenes[:]
    req.node_groups=avail.node_groups[:]
for path in files:
    with bpy.data.libraries.load(str(path),link=True) as (avail,req):
        req.materials=avail.materials[:]
        if 'Nature_Bank' in path.name:
            req.objects=avail.objects[:]
            req.node_groups=avail.node_groups[:]
            req.meshes=avail.meshes[:]
sceneobjects={o for s in bpy.data.scenes if s.library for o in s.objects}
print('SCENE',[(s.name,len(s.objects))for s in bpy.data.scenes],len(sceneobjects))
ref={o:[] for o in bpy.data.objects}
for o in bpy.data.objects:
 for m in o.material_slots:
    if m.material:ref.setdefault(m.material,[]).append(o)
candidates={o for o in bpy.data.objects if o.name=='B4 form • iron'}
candidates.update(bpy.data.materials)
usr=bpy.data.user_map(subset=candidates)
def describe(o):
 return '%s:%s'%(o.bl_rna.identifier,o.name)
def lib(o):
 return Path(o.library.filepath).stem if o.library else ''
def key(m):
 return ('A' if lib(m)=='Hidden_Village_Scene_Light' else lib(m))+'|'+m.name
mat=[]
for m in bpy.data.materials:
 if not m.library:continue
 os=ref.get(m,[])
 u=usr.get(m,[])
 mat.append([key(m),key(m) in spec, len(os),sum(o in sceneobjects for o in os),sum(o in sceneobjects and not o.hide_render for o in os),len(u),' | '.join(sorted(describe(x)for x in u)[:10]),' | '.join(sorted(x.name for x in os)[:10])])
 if m.name.startswith('GS Ground'):print('GROUND',mat[-1])
with (out/'MaterialOwners.csv').open('w',encoding='utf-8-sig',newline='')as f:
 w=csv.writer(f);w.writerow(['material key','E2','objects','scene','render enabled objects','datablock owners','owner sample','object sample']);w.writerows(sorted(mat))
iron=[]
for obj in bpy.data.objects:
 if obj.name=='B4 form • iron':
    iron.append(dict(name=obj.name,location=list(obj.location),hidden=obj.hide_render,scene=obj in sceneobjects,collections=[c.name for c in obj.users_collection],users=[describe(x)for x in usr.get(obj,())],mesh=obj.data.name,uses_mesh=[x.name for x in bpy.data.objects if x.data==obj.data]))
print('IRON',iron);(out/'Iron.json').write_text(json.dumps(iron,ensure_ascii=False),encoding='utf8')
print('DONE',len(mat))

import array,collections
edges=collections.defaultdict(set)
for sc in bpy.data.scenes:
 if sc.library:
    def walk(col,deny,parents):
        deny=deny or col.hide_render
        for ob in col.objects:
            edges[ob].add((deny or ob.hide_render,parents+'/'+col.name))
        for sub in col.children:
            walk(sub,deny,parents+'/'+col.name)
    walk(sc.collection,False,'')
print('IRON RENDER',[(q.name,list(edges[q])) for q in bpy.data.objects if q.name=='B4 form • iron'])
count={}
def polygons(mesh):
 if mesh not in count:
    n=len(mesh.polygons)
    if len(mesh.materials)<=1:count[mesh]={0:n}
    else:
        idx=array.array('i',[0])*n
        mesh.polygons.foreach_get('material_index',idx)
        count[mesh]=collections.Counter(idx)
 return count[mesh]
slots=[]
for obj in bpy.data.objects:
 if obj.type!='MESH' or not obj.library:continue
 for i,s in enumerate(obj.material_slots):
    if not s.material:continue
    slots.append([key(s.material),lib(obj),obj.name,int(obj in sceneobjects),int(any(not h for h,_ in edges[obj])),i,polygons(obj.data).get(i,0),','.join(m.type for m in obj.modifiers),' | '.join(sorted(l for _,l in edges[obj]))])
with (out/'BlenderSlots.csv').open('w',encoding='utf-8-sig',newline='')as f:
 w=csv.writer(f);w.writerow(['material','library','object','in scene','render path','slot','polygons','modifiers','collections']);w.writerows(sorted(slots))
print('SLOTS',len(slots))
