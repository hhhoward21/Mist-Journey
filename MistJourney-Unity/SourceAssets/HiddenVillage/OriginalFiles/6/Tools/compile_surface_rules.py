"""Compile read-only E2 and E3 metadata to small Unity look-up tables. Python 3.10+, Pillow, NumPy."""
from hv_common import *
from hv_contracts import geometry
from PIL import Image
import argparse, re
def compile_look(a,d):
 v=d/'Validation';resources=d/'HiddenVillage_Unity6_URP/Assets/HiddenVillage/Resources'
 spec=read(a/'E2/Materials/Material_Rebuild_Spec.json');images=spec['images'];mats=spec['materials']
 table=read(a/'E3_Binary/Global_String_and_Family_Table.json')
 roles=read(a/'E3_Binary/Render_Ownership_Manifest.json')['files'];geo=read(a/'E3_Binary/Vertex_Channel_Manifest.json')['files']
 grass=read(a/'E2/Streaming/Grass_System_Data.json');fx=read(a/'E2/Streaming/Dynamic_FX_Emitters.json')
 grassIDs=set(grass['prototypes'].values());fxIds={e['source']['id']for e in fx['emitters'].values()}
 check(len(roles)==len(geo)==4179 and len(mats)==1300 and len(grassIDs)==8,'E2 profile')
 trees={x for f in table['families']if f['category']=='Tree' for x in f['LOD']}
 plants={x for f in table['families']if f['category']=='Flora' for x in f['LOD']}
 models={r['id']:r for r in table['models']};derived={k for k,x in models.items()if x['kind']=='Derived'}
 alpha={};opaque=set()
 for name,h in images.items():
  p=a/h['file'];check(filehash(p)==h['sha256'],'Texture mismatch '+name)
  with Image.open(p)as pic:
   check(list(pic.size)==h['size'],name);alpha[name]=('A'in pic.getbands()and pic.getchannel('A').getextrema()[0]<128)
 def baseinfo(k,q):
  graph=q.get('graph')or {};nodes=graph.get('nodes',{});edges=graph.get('links',[])
  refs=q['images'];maps={};options=[]
  for n,node in nodes.items():
   image=node.get('image')
   if image not in refs:continue
   goals=[(dst,slot)for name,port,dst,slot in edges if name==n and port=='Color']
   if any('NormalMap'in nodes.get(dst,{}).get('type','') for dst,_ in goals):maps['normal']=image;continue
   if any('Roughness' in port for _,port in goals) or '_rough' in image:maps['rough']=image;continue
   if '_disp' in image:maps['height']=image;continue
   if images[image]['space']!='sRGB':continue
   score=100*any(port=='Base Color'for _,port in goals)+50*('_diff' in image)+20*bool(goals)+15*alpha[image]-100*('CampusGround_Albedo'in image)
   options.append((score,image))
  if options:maps['albedo']=max(options)[1]
  if 'albedo'not in maps and len(refs)==1 and images[refs[0]]['space']=='sRGB':maps['albedo']=refs[0]
  for i in refs:
   if '_rough_'in i:maps.setdefault('rough',i)
   if '_disp_'in i:maps.setdefault('height',i)
  if k.startswith('A|CampusGround •'):
   maps.update(albedo='A|CampusGround_Albedo.png',soil='A|brown_mud_03_diff_2k.jpg',mask='A|RoadSoilCoverage.png',rough='A|brown_mud_03_rough_2k.jpg',height='A|brown_mud_03_disp_2k.png')
  for n in list(maps):check(maps[n]in images and maps[n]in refs,('image key',k,n))
  inputs=next(iter(q.get('principledInputs')or []),{})
  def param(suffix,default):
   return next((val for key,val in inputs.items()if key.split(' ',1)[-1]==suffix),default)
  rgb=param('Base Color',q.get('base',[.6,.6,.6,1]))
  if not isinstance(rgb,list):rgb=[.6,.6,.6,1]
  rgb=rgb[:3]
  if 'albedo'in maps and rgb==[.800000011920929]*3:rgb=[1,1,1]
  scales=[x for o in q.get('scaleInputs',[])for key,x in o.items()if isinstance(x,list)and len(x)==3 and all(abs(w)>1e-5 for w in x)and max(map(abs,x))<200]
  scale=next((x for x in scales if min(x)>0),[.32,.32,.32])
  scale=[abs(scale[i]) for i in [0,2,1]]
  return dict(key=k,color=rgb,rough=float(param('Roughness',q.get('roughness',.55))),metal=float(param('Metallic',q.get('metallic',0))),maps=maps,scale=scale,alpha=alpha.get(maps.get('albedo'),False),srcAW4=bool(q.get('AW4')))
 base={k:baseinfo(k,q)for k,q in mats.items()};rows={};active=collections.defaultdict(set);routes={};variants=[];indexes={};subset=set()
 for p,g in sorted(geo.items()):
  role=roles[p];src=role['source'];domain=role['domain'];routes[p]=[]
  if domain not in ['Carrier','Physics','Proxy'] and (role['visible']or src in trees|plants|grassIDs or any(src in x['LOD'] for x in table['families'])):subset.add(p)
  for key in g['materials']:
   q=mats[key];cat=q['category'];b=dict(base[key]);low=key.lower();maps=dict(b['maps']);b['maps']=maps
   soil=key.startswith('A|CampusGround •')
   noDraw=domain in ['Carrier','Physics','Proxy']or key in ['Physics|Solid','Builtin|Unassigned']
   wood=any(n in low for n in ['b3 wood','bark','trunk','bough','timber','wood grain','rock plain','stem wood'])
   static=domain=='B42' or ('_BLADETIP'in g['channels'] and '_HV_WIND'in g['channels'] and '|B42 ·' in key);leaf=(src in trees|plants|derived or static)and not wood
   water=cat=='WATER' and role.get('role')and 'limestone' not in low and not 'wet · material_' in low
   profile='';flow=-1;wind=0;lo=0.;height=1.
   if noDraw:family='Hidden';maps.clear()
   elif src in grassIDs:family='Meadow';wind=3
   elif water:
    family='Water';flow=int(g['flow']);profile='indigo'if 'indigo'in low else 'water_clock' if role['role']=='paddle_spill' else role['role'];maps.clear()
   elif leaf:family='Foliage'
   else:family='Lit'
   if family in ['Foliage','Meadow']:
    if src in models:
     bounds=models[src]['bounds'];lo=bounds[0][1];height=max(.001,bounds[1][1]-lo)
    channels=g['channels']
    if family=='Foliage':
     if g['flow']==1:wind=0
     elif all('TEXCOORD_'+str(i)in channels for i in [1,2,3]):wind=1
     elif '_BLADETIP'in channels:wind=3
     elif src in models:wind=2
     else:wind=0
   cut=float(q.get('alphaClipProposal')or (.44 if family in ['Foliage','Meadow'] else .5))if b['alpha'] and (family in ['Foliage','Meadow']or q.get('alphaClipProposal')is not None)else 0.
   if family=='Lit'and cat=='WATER':maps.clear()
   blend='Ground'if soil else 'Box'if cat=='BOX_TRIPLANAR' else 'UV'
   if blend=='UV'and ('TEXCOORD_0'not in g['channels']or g['flow']==0)and maps and family=='Lit':blend='Box'
   if family=='Meadow':maps['ground']='A|CampusGround_Albedo.png'
   if '_INSTANCE_TINT' in g['channels']:
    _,att,_,array,_=geometry(a/p)
    tint=array(att['_INSTANCE_TINT'])
    check(tint.shape[1]==4 and np.all(tint==tint[0]) and domain!='Prototype','nonuniform static tint')
    b['staticTint']=tint[0].tolist()
   if family=='Water':b['hydro']=any(x in g['channels']for x in ['_FALL','_B2_CONTACT','_FOAM','_RIFFLE'])
   b.update(family=family,profile=profile,flow=flow,foam=any(x in low for x in ['foam','lace','glint','rings']),wind=wind,low=lo,height=height,cut=cut,projection=blend,local=domain=='Prototype',cover=g['aw4'][0],sun=g['aw4'][1],hasColor='COLOR_0'in g['channels'])
   token=json.dumps(b,sort_keys=True)
   if token not in indexes:indexes[token]=len(variants);variants.append(b)
   ix=indexes[token];routes[p].append(ix)
   if p in subset:active[key].add(ix)
   if p in subset:check(family!='Hidden',('visible hidden',p,key))
 for key,q in mats.items():
  used=active[key];families=sorted({variants[i]['family'] for i in used});mapped=sorted({j for i in used for j in variants[i]['maps'].values()})
  emit=bool(set(q['usedBy'])&fxIds)
  if emit and not families:families=['FX']
  left=sorted(set(q['images'])-set(mapped))
  if key in ['Physics|Solid','Builtin|Unassigned']:state='NO_RENDER'
  elif not used and not emit:state='NO_RENDER' if q['usedBy']else 'UNUSED'
  elif emit or 'Water'in families or left or q['groups']or q['category']in ('PBR','BOX_TRIPLANAR','VEGETATION_ALPHA_WIND','WATER')or len(q['graph'].get('nodes',{}))>5:state='APPROXIMATED'
  elif q['category']=='SOLID'and not q['attributes'] and families==['Lit']:state='DIRECT'
  else:state='REBUILT'
  reason={'NO_RENDER':'No independent visual draw in E2 or carrier/physics only','UNUSED':'No current use','DIRECT':'Constant solid inputs','REBUILT':'Vertex/parameter driven lighting','APPROXIMATED':'Converted node graph or source-specific shading, no pixel parity'}[state]
  if emit:reason='Procedural spray/rain quad using the exported emitter attributes'
  rows[key]=dict(reason=reason,status=state,category=q['category'],usedByCount=len(q['usedBy']),activeMesh=bool(used),families=families,variants=sorted(used),images=mapped,unmappedInputImages=left,sourceTarget=q['target'],materialParity='NOT_RENDER_TESTED')
 counts=Counter(q['status']for q in rows.values());live=Counter(q['status']for q in rows.values() if q['activeMesh'])
 check(len(derived)==88 and derived<={roles[k]['source']for k in subset} and all(len(routes[p])==len(v['materials']) for p,v in geo.items()),'coverage')
 check({v['profile'] for v in variants if v['family']=='Water'}=={'indigo','lake','river','water_clock','waterfall','stream_pool','aqueduct','travertine'},'water roles')
 check(all(v['wind']==0 for p in geo if geo[p]['flow']==1 for v in [variants[i]for i in routes[p]]),'flow used as wind')
 compact=dict(version='B4.4E3C',variants=variants,routes=routes,maskBounds=grass['maskBoundsBlenderXY'],sourceSpecSHA=filehash(a/'E2/Materials/Material_Rebuild_Spec.json'))
 write(resources/'HVSurfaceIndex.json',compact)
 summary=dict(sourceCount=len(rows),sourceWithUses=sum(bool(q['usedBy'])for q in mats.values()),imageIds=len(images),imageFiles=len(read(a/'E3_Binary/Material_Inventory.json')['physicalFiles']),imagePathsInSpec=len(set(q['file']for q in images.values())),modelFiles=len(geo),primitiveBindings=sum(map(len,routes.values())),activeKeys=sum(live.values()),activeStatus=live,allStatus=counts,activePending=live['PENDING'],hydroDraws=sum(bool(variants[i].get('hydro')) for x in routes.values() for i in x),staticTintDraws=sum('staticTint'in variants[i]for x in routes.values() for i in x),visibleWithoutCover=sum(not variants[i]['cover']for p in subset for i in routes[p]),visibleWithoutSun=sum(not variants[i]['sun']for p in subset for i in routes[p]),variants=len(variants),derivedIDs=len(derived),staticWithoutWind=sum(v['family']=='Foliage'and v['wind']==0 for v in variants),mappedActiveImageIDs=len(set(j for q in rows.values()for j in q['images'])),unityEditor='NOT_RUN',gpu='NOT_RUN')
 write(v/'B4_4E3C_Material_Restoration_Report.json',dict(summary=summary,materials=rows,variantLookup='Assets/HiddenVillage/Resources/HVSurfaceIndex.json'))
 md=['# 隱村 E-3C 材質綁定清冊','','原始用途、實際可見網格與特效分開統計。DIRECT 為直接參數，REBUILT 為重建，APPROXIMATED 為近似。NO_RENDER 包含物理、純程序載體及本階段未繪製的來源，UNUSED 為無使用紀錄。這些狀態不代表已取得 Unity 畫面。','','Lit 處理實體和投影，Foliage 與 Meadow 處理受風葉片和原草叢，Water 依宿主決定水色，FX 用於動態粒子。未重現的輸入圖及變體編號詳見同名 JSON。','','| 來源材質鍵 | 狀態 | 用途 | 實際使用圖數 |','| --- | --- | --- | ---: |']
 for k,r in sorted(rows.items()):md.append('| '+k.replace('|','\\|')+' | '+r['status']+' | '+(', '.join(r['families'])or'—')+' | '+str(len(r['images']))+' |')
 (v/'B4_4E3C_Material_Restoration_Report.md').write_text('\n'.join(md)+'\n',encoding='utf-8');print(summary)
if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('assembled',type=Path);ap.add_argument('--output',type=Path,default=Path(__file__).resolve().parents[1]);args=ap.parse_args();compile_look(args.assembled,args.output)
