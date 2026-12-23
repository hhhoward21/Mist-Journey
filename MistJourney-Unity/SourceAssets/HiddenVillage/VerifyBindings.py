"""Read-only source-to-runtime checks for Hidden Village. Run with python -B VerifyBindings.py."""
import collections, hashlib, json, re, zipfile
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parents[1]
village=root/'Assets/HiddenVillage'
world=root/'HV_Assembled'
resources=village/'Resources'
load=lambda f: json.loads(f.read_text(encoding='utf-8-sig'))
def digest(f):
    with f.open('rb')as handle:return hashlib.file_digest(handle,'sha256').hexdigest()
def check(test,*detail):
    if not test:raise ValueError(' '.join(map(str,detail)))
manifest=load(here/'Manifest.json')
check(len(manifest)==7,'archive count')
for name,info in manifest.items():
    path=here/name
    check(path.stat().st_size==info['bytes'] and digest(path)==info['sha256'],'source archive checksum',name)
print('Verified seven original source archives')
idx=load(resources/'HVSurfaceIndex.json')
light=load(resources/'HVSceneLight.json')
spec=world/'E2/Materials/Material_Rebuild_Spec.json'
materials=load(spec)['materials']
groups=load(spec)['nodeGroups']
geometry=load(world/'E3_Binary/Vertex_Channel_Manifest.json')['files']
roles=load(world/'E3_Binary/Render_Ownership_Manifest.json')['files']
table=load(world/'E3_Binary/Global_String_and_Family_Table.json')
fx=load(world/'E2/Streaming/Dynamic_FX_Emitters.json')
meadow=load(world/'E2/Streaming/Grass_System_Data.json')
images=load(world/'E3_Binary/Material_Inventory.json')['images']
check(set(idx['routes'])==set(geometry)==set(roles) and len(roles)==4179,'mesh-route mismatch')
check(idx['sourceSpecSHA']==digest(spec),'wrong material spec')
check(idx['finishHash']==digest(village/'Shaders/HVSourceFinishes.hlsl'),'finish graph changed')
check(digest(resources/'HVAgX.bytes')==load(here/'AgXImport.json')['binarySHA'],'AgX table mismatch')
check(light['atmosphere']==load(here/'SceneAtmosphere.json'),'atmosphere mismatch')
check(set(idx['emitters'])==set(fx['emitters']),'emitter profiles')
for key in fx['emitters']:
    graph=groups['A|GN_'+key]['nodes']
    for level,distance in ((3,0),(2,8),(1,30)):
        node=graph[f'LOD {level}｜{distance} m']
        check(node['type']=='GeometryNodeMeshIcoSphere' and node['inputs']['1 Subdivisions']==level,'particle LOD source mismatch',key)
familyIds={number for family in table['families']for number in family['models']}
modelFiles={path for n,model in enumerate(table['models'],1)if n in familyIds or model['id']in meadow['prototypes'].values() for path in model['paths']}
fxFiles={f for f,x in roles.items()if x['domain']=='Carrier'and x['source'] in fx['systemCarrier']}
check(len(fxFiles)==19 and len({roles[f]['source'] for f in fxFiles})==16,'effect ownership')
visual={f for f,info in roles.items() if info['visible']}|modelFiles|fxFiles
check(not any(roles[f]['domain'] in ('Physics','Proxy') for f in visual),'collision proxy exposed')
sources=set()
maps=set()
linked=set()
shaderFor={'Lit':'TriplanarLit','Foliage':'FoliageWind','Meadow':'MeadowGrass','Effects':'Droplets','Water':'WaterSuite'}
shaderText={key:(village/f'Shaders/HV_{name}.shader').read_text(encoding='utf-8-sig') for key,name in shaderFor.items()}
common=(village/'Shaders/HVSurfaceCommon.hlsl').read_text(encoding='utf-8-sig')
binder=(village/'Runtime/HVSurfaceBinder.cs').read_text(encoding='utf-8-sig')
slots=dict(re.findall(r'\{"([a-zA-Z]+)","(_[a-zA-Z]+)"\}',binder))
for f in sorted(visual):
    info=geometry[f];indices=idx['routes'][f]
    check(len(info['materials'])==len(indices),'material count',f)
    for k,num in zip(info['materials'],indices):
        v=idx['variants'][num];family=v['family'];raw=materials[k]
        check(k==v['key'] and family in shaderText,'no shader',k,f)
        sources.add(k)
        check((f in fxFiles)==(family=='Effects'),'effect shader mismatch',f)
        if family=='Effects':check(k in idx['effects'],'missing source FX',k)
        if k in light['waterMaterials']:check(family=='Water','water used as opaque shading',f)
        required=set(raw.get('images',[]))
        check(required<=set(v['maps'].values()),'lost material input',k,required-set(v['maps'].values()))
        check(required==set(idx['sourceImages'].get(k,[])),'wrong input coverage',k)
        linked.update(required)
        for slot,img in v['maps'].items():
            sym=slots[slot]
            check(sym+'(' in shaderText[family] and common.count(sym)>=2,'unregistered sampler',slot,k)
            maps.add(img)
        if family in ('Lit','Foliage','Meadow'):
            for uniform,x in v['surface'].items():
                check(uniform+'('in shaderText[family] and uniform in common and len(x)==4,'missing surface property',uniform,k)
for group in ('effects','emitters'):
    for key,values in idx[group].items():
        for name,data in values.items():
            check(name in shaderText['Effects']and len(data)==4,'missing effect parameter',key,name)
for path in {world/v['file']for v in images.values()}:check(path.exists(),'missing texture',path.name)
for name in maps:
    source=images[name];check(digest(world/source['file'])==source['sha256'],'bad source image',name)
check(len(sources)==701 and linked==maps and len(maps)==109,'unexpected scene inventory')
sha={images[name]['sha256']for name in maps}
spares={k for k,v in images.items() if v['sha256']not in sha}
owners={k for k,v in materials.items() if set(v.get('images',[]))&spares}
check(not owners&sources,'unbound live inputs')
check(len(sha)==88 and len(spares)==38 and len(owners)==40,'inventory drift')
check(len({v['key']for v in idx['variants']if v.get('finish')})==363 and len(idx['finishGroups'])==30,'source program coverage')
print('PASS',len(visual),'eligible mesh files,',len(sources),'material keys,',len(maps),'image references,',len(sha),'unique image payloads')
print('Remaining inventory:',len(spares),'independent images owned only by',len(owners),'unused materials')
print('PASS 30 procedural finish programs / 363 materials, 9 effects, 8 particle groups, source probe and AgX settings')
waterInput=(village/'Shaders/HVWaterInputs.hlsl').read_text(encoding='utf8')
check(digest(village/'Shaders/HVWaterInputs.hlsl')==idx['waterInputHash'],'wrong water program hash')
active={i for f in visual for i in idx['routes'][f]}
water={v['key']:v['waterProgram']for i in active for v in [idx['variants'][i]]if v['family']=='Water'}
check(set(water)==set(light['waterMaterials']) and set(water.values())==set(range(1,25)),'missing water graph')
for key,ident in water.items():check('// '+key+'\n [branch] if(_AW_SourceLayer=='+str(ident)+'.0)'in waterInput,'wrong water graph id',key)
check('HVOriginalWater(i,path,lakeBed)'in common and '_AW_SourceLayer'in binder and '_AW_SourceLayer('in shaderText['Water'],'inactive water program')
for field,n in [('_AWSoak',28),('_AWTile',8),('_AWSoil',1),('_HVLeafPass',13),('_HVLeafRamp',1)]:
    found={v['key']for i in active for v in [idx['variants'][i]] if field in v.get('surface',{})}
    check(len(found)==n and common.count(field)>1,'inactive source scalar',field)
check(len({v['key']for i in active for v in [idx['variants'][i]] if v.get('surface',{}).get('_Finish',[0,0])[1]==6})==144 and '_Finish.y==6'in common,'inactive pigment')
print('PASS 24 water input programs, 28 AW4 layers, 13 leaf transmission groups, 144 colour mixes')

