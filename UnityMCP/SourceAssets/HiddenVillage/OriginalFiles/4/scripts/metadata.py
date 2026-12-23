from core import *
import struct
from PIL import Image
groups=get('groups');imgs=get('images');materials=get('materials');img={}
W=get('world');cat=read(cfg/'Prototype_Catalog.json');models=cat['models'];alias=cat['aliases'];stats={s['name']:s for s in get('stats')};reg=read(E1/'Colliders/Registry.json')
C=np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)
def mat(o):
 m=np.array(o['mat']);return np.c_[C@m[:3,:3]@C.T,unity(m[:3,3])]
for k,(name,space,alpha)in imgs.items():
 p=P('src/textures')/name
 with Image.open(p)as im:sz=im.size
 img[k]=dict(file='Textures/'+name,space=space,alpha=alpha,sha256=sha(p),size=sz)
roles=collections.defaultdict(set);bySrc=collections.defaultdict(list);usage=collections.defaultdict(set);gf='A|GN_Meadow • active camera, wind and watershed mask'
for r in W:
 bySrc[r['name']].append(r)
 for p in r['parts']:
  for m in p['materials']:
   usage[m].add(r['source'])
   if r['water']:roles[m].add(r['water'])
for k,s in models.items():
 for m in (s['drawMaterials']if 'drawMaterials'in s else [m for p in s['parts']for m in p['materials']]):usage[m].add(k)
for n in get('fx'):
 for m in obs[n]['materials']:usage[m].add(obs[n]['id'])
def detail(graph,seen):
 if not graph:return []
 a=list(graph['nodes'].values())
 for v in list(a):
  g=v.get('node_tree')
  if g in groups and g not in seen:seen.add(g);a.extend(detail(groups[g],seen))
 return a
materials['Builtin|Unassigned']=dict(name='Blender default, no assigned source slot',roughness=.5,base=[.8,.8,.8,1])
materials['Physics|Solid']=dict(name='No visual shader')
for k,m in materials.items():
 seen=set();nodes=detail(m.get('graph'),seen);images={v.get('image')for v in nodes if v.get('image')}
 at=sorted(set(v.get('attribute_name')for v in nodes if v.get('attribute_name')))
 for v in nodes:
  images.update(x for x in v.get('inputs',{}).values()if isinstance(x,str)and x in imgs)
 assert not images-img.keys(),images-img.keys()
 box=any(v.get('projection')=='BOX'for v in nodes)
 alpha=any('Transparent'in v['type']or 'Holdout'in v['type']for v in nodes) or 'leaf'in k.lower()
 wet=any('AW4_'in s for s in at)
 typ='BOX_TRIPLANAR' if box else 'VEGETATION_ALPHA_WIND' if alpha else 'PBR'if images else 'VERTEX_COLOR'if at or any('VertexColor'in v['type']for v in nodes)else 'SOLID'
 if roles[k] and re.search('Water|AW4|Foam|Fall|liquid|film|B2 |flow|veil|travertine',k,re.I):typ='WATER'
 if k=='Physics|Solid':typ='NO_RENDER'
 target='APPROXIMATED' if typ=='WATER'else 'REBUILT'if box or wet or alpha or len(nodes)>5 else 'DIRECT'
 maps=[v['inputs']for v in nodes if v['type']in ['ShaderNodeMapping','ShaderNodeVectorMath','ShaderNodeMath'] and (v['type']=='ShaderNodeMapping'or v.get('operation')in ['SCALE','MULTIPLY'])]
 bs=[v['inputs']for v in nodes if v['type']=='ShaderNodeBsdfPrincipled']
 m.update(target=target,category=typ,waterHosts=sorted(roles[k]),AW4=wet,attributes=at,alphaClipProposal=.5 if alpha and typ!='WATER'else None,scaleInputs=maps if box else [],principledInputs=bs,groups=sorted(seen),images=sorted(images),usedBy=sorted(usage[k]))
assert not (set(usage)-set(materials)),set(usage)-set(materials)
dump(E2/'Materials/Material_Rebuild_Spec.json',dict(status='Source contracts only. E3 must recreate node behavior, alpha, wind and wet response. Proposed cutoffs are defaults only. Material IDs from GLB extras or drawMaterials supersede legacy preview shaders.',channels=dict(color='COLOR_0 linear, not sRGB',UV0='Image UV: (u,1-v). Village flow metres kept unchanged',UV1_4='No V flip. Wind phase/strength, bend, root lock, wet/moss. Missing levels remain absent. Do not use these channels as lightmaps.',normals='glTF Y-up. Mirror X and reverse winding once during import. Reconstruct tangents for normal maps if absent.',custom='_AW4_COVER, _AW4_SUNBLOCK, _V77_NODE and named Blender data attributes when present.'),images=img,materials=materials,nodeGroups=groups))
src=P('src/work/blender-v78/assets');routes={k:np.array(p)*[-1,1,1]for k,p in read(src/'routes.json').items()};doors=[[unity(np.array(p)),unity(np.array(n))]for p,n in read(src/'doors.json')]
fx={}
for n in get('fx'):
 o=obs[n];attrs=dict(np.load(T/('pt'+o['id']+'.npz')));p=attrs['position'];w=np.array(o['mat'])
 fx[n]=dict(source=o,pointsLocalBlender=attrs,positionsUnity=unity(p@w[:3,:3].T+w[:3,3]),worldUnity=mat(o))
controls={n:dict(source=o,unityMatrix=mat(o))for n,o in obs.items()if o['kind']in ('CAMERA','LIGHT','LIGHT_PROBE','EMPTY')and o['scene']}
dump(stream/'Dynamic_FX_Emitters.json',dict(emitters=fx,worldControls=controls,scene=get('scene'),routesUnity=routes,doorsUnity=doors,cameraConvention='Transform of Blender local axes after basis change. Camera looks along local -Y in Unity basis, up -Z. For a Unity camera set forward/up explicitly.',systemCarrier=[r['source'] for r in W if r['layer']=='SystemCarrier'and not r['name'].startswith('Meadow')],rainContact=dict(object=obs['HV44 • Dynamic rain contact'],source='B/lib/Hidden_Village_Static_Geometry.blend',use='Dynamic rain only. Do not instantiate the backup AW4 shelter. Runtime FX reconstruction E3.'),nodeRef='E2/Materials/Material_Rebuild_Spec.json#nodeGroups'))
gn=groups[gf];v=gn['nodes'];origin=-np.array(v['Vector Math']['inputs']['1 Vector'][:2]);ext=1/np.array(v['Vector Math.001']['inputs']['1 Vector'][:2])
tufts={n:alias[n]for n,o in obs.items()if any(g.startswith('GrassTufts')for g in o['group'])}
assert len(tufts)==8
dump(stream/'Grass_System_Data.json',dict(prototypes=tufts,source=obs['Meadow • CampusGround and raised turf'],baseSource=obs['CampusGround']['id'],mode='Geometry Nodes render-only. Use CampusGround once and raised grass carrier as scatter surfaces only. Do not draw carrier as a second terrain.',mask=img['A|GrassMask_Clearance.png'],ground=img['A|CampusGround_Albedo.png'],maskBoundsBlenderXY=[origin,origin+ext],maskUV='(BlenderXY - min) / extent. BlenderXY=(-unityX,-unityZ). Blender bottom-left origin. Preserve graph edge offsets and samples.',graph=gn))
slots={s['name']:s for s in read(cfg/'B3_Slot_Override_Manifest.json')['slots']}
redirect={v[0]:v[1]for c in aud['controls'].values()for v in c['variants']if v[0]!=v[1]}
ledger=[];used=set();freq=collections.Counter()
for h in cs:
 n=h['object'];o=obs[n];i=o['id'];s=stats.get(n,{});r=[];reason=[];ref=[]
 def add(route,why,idx):
  if route not in r:r.append(route)
  reason.append(why);ref.append(idx)
 if n in bySrc:
  b=bySrc[n][0];g=b['base'];typ='STATIC_B42_FLORA_CHUNK'if g.startswith('B42')else 'STATIC_WORLD_CHUNK' if g.startswith('World')else 'STATIC_LANDMARK_OR_HORIZON'
  add(typ,'Evaluated real faces, independent of point/instance components',g+'/'+i)
  if b['layer']=='SystemCarrier':add('UNITY_DYNAMIC_SYSTEM','System geometry reference, never draw a second terrain',i)
  if b['colliders']:add('COLLIDER_PROXY','Selected solid slots only','Registry/'+i)
 if s.get('unculled'):add('INSTANCE_HOST_ACTIVE','Point index bijection. One physical point already realized.'if 'realized'in s else 'Source-index bijection at full distance',i)
 elif s.get('reason')=='FX_RENDER_ONLY':add('UNITY_DYNAMIC_SYSTEM','Separate point emitter, no static placement','Dynamic_FX_Emitters/'+n)
 elif s.get('reason')=='DISABLED_HISTORY':add('EXPLICIT_EXCLUDED','Historical host disabled, no evaluated placements in any run',i)
 if n.startswith('COL.'):add('COLLIDER_PROXY','Current tree or wood proxy',alias[n])
 elif n in slots or n in alias or n in redirect:add('INSTANCE_PROTOTYPE_BANK','Reserved slot, no mesh' if n in slots and not o['tri']else 'E-1 redirects old copy'if n in redirect else 'Referenced prototype, no standalone draw',alias.get(redirect.get(n,n),n))
 if o['kind']in ('CURVE','CAMERA','LIGHT','LIGHT_PROBE')or n.startswith(('AW4_','AW_B2_'))or n=='HV44 • Dynamic rain contact':add('UNITY_DYNAMIC_SYSTEM','Weather, camera, lighting or route reference',n)
 if not r:
  if o['group']==['00_Prototypes']:why='Unreferenced source template in author bank. No effective instance'
  elif all(o['hidden']):why='Viewport and render disabled'
  elif not o.get('tri'):why='Author transform datum or empty mesh. No evaluated faces or placements'
  else:raise ValueError((i,n,o['group']))
  add('EXPLICIT_EXCLUDED',why,i)
 assert i not in used;used.add(i);freq.update(r)
 ledger.append(dict(id=i,object=n,scene=o['scene'],source=o['lib'],group=o['group'],kind=o['kind'],mesh=o.get('mesh'),classB=h['classification'],hidden=o['hidden'],base=o.get('base'),tri=o.get('tri'),raw=s.get('raw'),instances=s.get('unculled',0),modifiers=o['mods'],routes=r,references=ref,reasons=reason))
assert len(ledger)==2313 and sum(x['scene']for x in ledger)==2312
dump(V/'Export_Routing_Ledger.json',ledger)
with (V/'Export_Routing_Ledger.csv').open('w',encoding='utf-8-sig',newline='')as f:
 w=csv.DictWriter(f,fieldnames=list(ledger[0]));w.writeheader()
 for r in ledger:w.writerow({k:json.dumps(v,ensure_ascii=False)if isinstance(v,list)else v for k,v in r.items()})
dump(V/'External_Datablocks.json',{n:dict(source=o,model=alias.get(n))for n,o in obs.items()if o['id']not in used})
print(freq,len(usage),len(img))
save('meta',dict(routes=freq,materials=len(usage),images=len(img),unassigned=sorted(usage['Builtin|Unassigned']),categories=collections.Counter(m['category']for m in materials.values()if m['usedBy']),dynamicPoints=sum(len(q['positionsUnity'])for q in fx.values()),mask=img['A|GrassMask_Clearance.png'],ground=img['A|CampusGround_Albedo.png']))
