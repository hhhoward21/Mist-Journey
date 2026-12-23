"""Generate only the runtime data addressed by current E2 family/LOD redirects."""
from CheckVillageInventory import *
import math
name=next(n for n in load(source/'Manifest.json') if 'B3_Unity' in n)
assert filehash(source/name)==load(source/'Manifest.json')[name]['sha256']
table=load(world/'E3_Binary/Global_String_and_Family_Table.json')
slots=load(world/'E2/Config/B3_Slot_Override_Manifest.json')['slots']
profile={'schema':1,'families':len(table['families']),'sourceSHA':filehash(source/name)}
with zipfile.ZipFile(source/name) as z:
    for section in ['Canopy','Understory']:
        data=json.loads(z.read('Unity/Interaction/'+section+'.json'))
        families={};items={}
        for key,value in data['models'].items():
            ids={s['resolved']for s in slots if s['model']==key}
            use=[j for j,f in enumerate(table['families']) if key==f['species'] or f'B3.{key}.L0' in f['names'] or ids.intersection(f['LOD'])]
            assert use and all(j not in families for j in use),key
            if section=='Canopy':
                assert len(value['tiles'])==256 and min(value['tiles'])>=0 and max(value['tiles'])<256
                assert value['width']>0 and len(value['dripSites'])>0
            else:
                assert 0<=value['flexibleFraction']<=1 and value['radiusXZ']>0
                assert abs(math.sqrt(sum(x*x for x in value['growthAxis']))-1)<0.0001
            items[key]=dict(value,families=use)
            families.update({j:key for j in use})
        print(section,len(items),len(families),'family ids')
        profile[section]=items
    ch=json.loads(z.read('Unity/Wind/Channels.json'))
    assert ch['TEXCOORD_3']==['rootLock','height'] and ch['TEXCOORD_4']==['mossPotential','wetnessResponse']
assert len(profile['Canopy'])==91 and len(profile['Understory'])==42
assert sum(len(v['dripSites']) for v in profile['Canopy'].values())==1444
graphs=load(world/'E2/Materials/Material_Rebuild_Spec.json')['nodeGroups']
emit=load(world/'E2/Streaming/Dynamic_FX_Emitters.json')['emitters']
def node(g,name,slot):return float(g['nodes'][name]['inputs'][slot])
def numbers(g,name):return list(g['nodes'][name]['inputs'].values())
rain=graphs['A|GN_Rain_Field']
profile['quality']={}
for key in emit:
    g=graphs['A|GN_'+key]
    name0=next(link[2]for link in g['links'] if link[0]=='Quality')
    n1=next(link[2]for link in g['links'] if link[0]==name0 and link[2].startswith('SUBTRACT'))
    n2=next(link[2]for link in g['links'] if link[0]==n1 and link[2].startswith('MULTIPLY'))
    rate=float(numbers(g,n2)[0])
    assert abs(rate-.54)<1e-6
    profile['quality'][key]=rate
profile['impact']={k:numbers(rain,n)[0] for k,n in {'duration':'ADD.012','durationSpread':'MULTIPLY.011','gravity':'MULTIPLY.016','scatter':'MULTIPLY.018','lift':'ADD.015','width':'MULTIPLY.022','height':'MULTIPLY.025','startFade':'平滑過渡','box':'SCALE'}.items()}
profile['sizing']=[numbers(rain,'補償輪廓投影面積'+s)[0] for s in ['.002','.001','']]
profile['near']=numbers(rain,'Map Range')
assert len(profile['quality'])==8 and len(profile['near'])==4
assert abs(float(profile['impact']['box'])-36)<1.e-6
target=resources/'HVBiomes.json'
target.write_text(json.dumps(profile,ensure_ascii=False,separators=(',',':')),encoding='utf8')
print(target.name,profile['impact'],profile['sizing'],target.stat().st_size)
