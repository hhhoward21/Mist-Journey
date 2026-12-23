"""Compile additional source group inputs to the runtime material index. Safe to re-run."""
from CheckVillageInventory import *
from pathlib import Path
import collections
spec=load(world/'E2/Materials/Material_Rebuild_Spec.json');groups=spec['nodeGroups'];mats=spec['materials']
index=load(resources/'HVSurfaceIndex.json')
def value(g,n):return next(iter(g['nodes'][n]['inputs'].values()))
def scalar(field,suffix,default):
    return next((v for k,v in field.items() if k.endswith(' '+suffix)),default)
def profile(key):
    raw=mats[key];out={}
    wet=next((k for k in raw['groups'] if 'AW4_Wet_' in k),None)
    if wet:
        kind=wet.split('AW4_Wet_')[1].split('.')[0];g=groups[wet]
        number=['Road','Rock','Stone','Wood','Grass','Tile'].index(kind)+1
        # On road surfaces the source derives both coefficients from RoadSoilCoverage.
        tile=kind=='Tile'
        if kind=='Road':
            mask=[value(g,n) for n in ['MULTIPLY.014','MULTIPLY.015','MULTIPLY.022','MULTIPLY.023']]
            out['_AWSoil']=mask
            gain,shade=mask[0],mask[2]
        else:
            gain=value(g,'MULTIPLY.016')
            shade=value(g,'ADD.008') if tile else value(g,'MULTIPLY.024')
        rough=value(g,'MULTIPLY.030' if tile else 'MULTIPLY.027')
        out['_AWSoak']=[number,gain,shade,rough]
        if tile:out['_AWTile']=[*value(g,'MULTIPLY.024'),value(g,'MULTIPLY.026')]
    if any('translucency'in q for q in raw['groups']):
        graph=raw['graph']
        name,group=next((name,g) for name,g in graph['nodes'].items()if 'translucency'in str(g.get('node_tree','')))
        ip=group['inputs']
        color=scalar(ip,'TRANSLUCENCY',[-1,-1,-1])
        factor=scalar(ip,'Value',1.0)
        # Input_13 on this group is the source brightness ramp driven by the leaf image.
        edge=next((graph['nodes'][s] for s,port,n,dst in graph['links'] if n==name and dst=='Input_13' and 'ramp' in graph['nodes'][s]),None)
        if edge:
            (p,a),(q,b)=edge['ramp'];out['_HVLeafRamp']=[p,q,a[0],b[0]]
        out['_HVLeafPass']=[*color[:3],factor]
    return out
hit=set();rows=[];blends=[]
for v in index['variants']:
    if v['family'] not in ['Lit','Foliage','Meadow']:continue
    key=v['key']; extra=profile(key)
    graph=mats[key]['graph'];nodes=graph['nodes'];finish=v['surface']['_Finish']
    # A direct vertex colour link replaces the unconnected BSDF fallback.
    if v['family']=='Lit' and ['Color Attribute','Color','Principled BSDF','Base Color'] in graph['links']:
        v['color']=[1,1,1]
    # These plain-colour and textured models have a tint mix but no image ramp.
    # Match the actual alpha and source multiplier without altering other pigments.
    if finish[1] in (0,6):
        for n,port,d,slot in graph['links']:
            attr=nodes[n].get('attribute_name')
            if attr not in ('instance_tint','B41_pigment') or port!='Color':continue
            assert nodes[d]['blend_type']=='MULTIPLY'and slot=='Color2'
            driver,output=next((k,q) for k,q,t,s in graph['links']if t==d and s=='Fac')
            if driver==n:
                assert output=='Alpha';weight=1.0
            else:
                assert nodes[driver]['operation']=='MULTIPLY' and any(k==n and q=='Alpha'and t==driver for k,q,t,s in graph['links'])
                weight=next(iter(nodes[driver]['inputs'].values()))
            finish[1]=6;finish[3]=weight
            blends.append([key,v['family'],attr,weight,d]);break
    if not extra:continue
    if key not in hit:rows.append([key,' | '.join(mats[key]['groups']),json.dumps(extra,ensure_ascii=False,separators=(',',':'))])
    hit.add(key);v['surface'].update(extra)
count=collections.Counter(k for m in hit for k in profile(m))
assert count['_AWSoak']==28 and count['_HVLeafPass']==13 and count['_HVLeafRamp']==1,count
index['finishHash']=filehash(assets/'Shaders/HVSourceFinishes.hlsl')
target=resources/'HVSurfaceIndex.json'
target.write_text(json.dumps(index,ensure_ascii=False,separators=(',',':')),encoding='utf8')
with (out/'Review2/MaterialInputs.csv').open('w',newline='',encoding='utf-8-sig')as f:
    w=csv.writer(f);w.writerow(['來源材質','原始節點群組','接入的 Unity 材質參數']);w.writerows(rows)
print('Layer bindings',count,'distinct material keys',len(hit),'finish hash',index['finishHash'])
assert len({row[0]for row in blends})==144 and len(blends)==180
with (out/'Review2/TintInputs.csv').open('w',newline='',encoding='utf-8-sig')as f:
    w=csv.writer(f);w.writerow(['material','family','source attribute','alpha multiplier','mix node']);w.writerows(blends)
print('Exact source alpha multipliers',len(blends),'variants',len({row[0]for row in blends}),'materials')
