from pathlib import Path
import sys,struct,collections,csv,re,hashlib,zipfile,datetime,json
sys.path.insert(0,str(Path.cwd()/'UnityMCP/SourceAssets/HiddenVillage'))
from CheckVillageInventory import *
a=Path(__file__).resolve().parent
def read(n):
 with (a/n).open(encoding='utf-8-sig',newline='')as h:return list(csv.reader(h))[1:]
def write(n,head,rows):
 rows=list(rows)
 with (a/n).open('w',encoding='utf-8-sig',newline='')as h:
    w=csv.writer(h);w.writerow(head);w.writerows(rows)
 assert len(read(n))==len(rows)
r=load(a/'Probe41/RuntimeRoutes.json');g=load(world/'E3_Binary/Vertex_Channel_Manifest.json')['files'];m=load(world/'E2/Materials/Material_Rebuild_Spec.json')['materials'];ac={k for f in r['scene']+r['models']for k in g[f]['materials']}
z=zipfile.ZipFile(next(source.glob('*Prototypes*zip')));led=json.loads(z.read('Validation/Export_Routing_Ledger.json'))
cuts=[x.split(';') for x in (a/'Probe41/shore.txt').read_text(encoding='utf8').splitlines()]
def concat(seq):return ' | '.join(map(str,seq))
def ixby(seq):
 d=collections.defaultdict(list)
 for k,v in seq:d[k].append(v)
 return d
src=load(a/'rows.json'); verify=load(a/'hashes.json'); snap=verify['world'];assert verify['stream']==snap
assert all(snap[f]==v['sha256'] for f,v in g.items())
assert all(not v.get('binSHA') or snap[f[:-5]+'.bin']==v['binSHA'] for f,v in g.items())
past={q[0]:q for q in read('../HiddenVillage-Usage.csv')}
assert all(past[x[0]][10]==x[7] and past[x[0]][2]==x[2] for x in src if x[0].startswith('HV'))
tab=load(world/'E3_Binary/Global_String_and_Family_Table.json')
idx=load(resources/'HVSurfaceIndex.json')
spec=load(world/'E2/Materials/Material_Rebuild_Spec.json')
img=spec['images']; assert img==load(world/'E3_Binary/Material_Inventory.json')['images']
assert all(snap[v['file']]==v['sha256'] for v in img.values())
fx=load(world/'E2/Streaming/Dynamic_FX_Emitters.json')
light=load(resources/'HVSceneLight.json')
assert all(fx['scene'][k]==v for k,v in light['controls'].items())
assert {x['object']for x in led if x['kind']=='LIGHT'}=={x['name']for x in light['areaLights']+[light['sun']]}
assert set(fx['routesUnity'])=={x['object']for x in led if x['kind']=='CURVE'}
reg=load(world/'E1/Colliders/Registry.json')
frames=reg['structuralFrames']
models=load(world/'Resolved_Models.json')['models']
slots=load(world/'E2/Config/B3_Slot_Override_Manifest.json')['slots']
sby={x['name']:x for x in slots};old={x['old'][:-5]:x for x in slots}
fframe={x['resolved']:x['model']for x in slots if x['model']in frames}
assert len(fframe)==51
byobj=ixby((v['source'],f)for f,v in g.items())
sc=set(r['scene']);mod=set(r['models']); ph=set(r['physical']);alt=set(r['guardedAlternate']); pos=sc|mod
assert mod==set(load(a/'Probe41/Lod.json')['paths'])
assert sc==set(load(a/'RuntimeRoutes.json')['scene'])
assert all(not v['spawnVisual']and set(byobj[v['visualSource']])&sc for v in frames.values())
assert all(x['resolved']in fframe or set(models[x['resolved']])<=mod for x in slots)
excluded={'A|Material_530','A|Material_531'}
loss={(f,int(i)):int(b)-int(c) for f,i,k,b,c in cuts}
empties={(f,int(i))for f,i,k,b,c in cuts if int(c)==0}
toMat=ixby((k,f)for f in pos for i,k in enumerate(g[f]['materials'])if (f,i)not in empties)
live=set(toMat)
assert ac-live==excluded and len(live)==699
linked={name for k in live for name in m[k]['images']}
assert len(linked)==107
bysha=ixby((v['sha256'],k)for k,v in img.items())
visible={img[k]['sha256']for k in linked}
assert len(visible)==86
spare={v['sha256']for v in img.values()}-visible
owners=ixby((img[n]['sha256'],k)for k,v in m.items()for n in v['images'])
effectids={v['source']['id']:k for k,v in fx['emitters'].items()}
byfx={k:effectids[v['usedBy'][0]]for k,v in m.items()if v.get('usedBy')and v['usedBy'][0]in effectids}
assert len(byfx)==8 and set(byfx.values())==set(idx['emitters'])
shsrc=ixby((row[7],row[0])for row in src if row[7])
mowner={x[0]:x for x in read('MaterialOwners.csv')}
bimages=read('BlenderImages.csv')
qname=lambda x:('A' if x[0].endswith('_Light.blend')else Path(x[0]).stem)+'|'+x[1]
bm=ixby((x[3],qname(x))for x in bimages if x[3])
bmissing=[x for x in bimages if qname(x)in live and x[6]=='True' and x[7]=='False' and not any(i.split('|',1)[1]==x[2] for i in m[qname(x)]['images'])]
assert not bmissing
byhost=ixby((x['host'],n)for n,x in enumerate(tab['families']))
refcount={f:sum(r['familyRows'][i] for i in v) for f,v in byhost.items()}
assert {i['id']:i['instances'] for i in led if 'INSTANCE_HOST_ACTIVE'in i['routes']}==refcount
assert len(led)==2313 and len(refcount)==412
assert sum(x['raw'] or 0 for x in led)==331777
leg=[];issues=[]
def objrole(x):
 id=x['id'];name=x['object'];rs=x['routes'];kind=x['kind'];ref=x['references']
 if 'EXPLICIT_EXCLUDED'in rs:
  if x['raw']:return '舊版停用放置點','原始匯出停用，沒有有效放置',id
  if 'template' in x['reasons'][0]:return '原型庫備用','匯出無實例',id
  if 'disabled'in x['reasons'][0]:return '原檔隱藏','原檔停用視窗及渲染',id
  return '空物件或定位點','無可輸出面或放置紀錄',id
 if id in refcount:return '正式放置','已比對所有矩陣與分區'+('，另有一筆已實體化' if id=='O0847' else ''),id
 if 'INSTANCE_PROTOTYPE_BANK'in rs:
  mid=sby[name]['resolved']if name in sby else id if id in byobj else ref[0]
  if mid in fframe:return '框架已由主體取代',fframe[mid]+' → '+frames[fframe[mid]]['visualSource'],mid
  if mid=='O0674':return '未放置原型','B4_Prototypes 集合禁止渲染，無實例',mid
  assert set(byobj[mid])&mod,(id,mid)
  return ('原型改指其他模型' if mid!=id else '放置或草地原型'),'模型在現行選擇範圍內',mid
 if id=='O0896':return '停用重複碰撞','由 O1246 橋面取代',id
 if id=='O1239':return '降雨條件','HV44 衍生 195 格遮雨資料',id
 if id=='O1430':return '草地生長面','轉為 195 格草根資料，非第二層地面',id
 if id in effectids:
  rain=name in ('AW_EaveDrops','Rain_Field')
  return ('降雨條件'if rain else '動態粒子'),str(x['raw'])+' 個來源點，'+('目前預設無雨' if rain else '依時間、視距和視角篩選'),id
 if kind=='LIGHT_PROBE':return '原始探針預設關閉','AW_Probe=false，湖面另有反射相機',id
 if kind=='LIGHT':return '光照參數','HVSceneLight，主光或區域光換算',id
 if kind=='CURVE':return '路徑資料','用於鄰近區塊載入優先度，未實作成玩家自動導航',id
 if kind=='CAMERA':return '參考相機','原版機位供校對，遊戲採第三人稱',id
 if kind=='EMPTY':return '控制參考','定位或組織物件，無單獨網格',id
 if id=='O1939':return '湖岸特殊處理','移除反射板，保留其他幾何',id
 if set(byobj[id])&sc:return ('特效載體' if id in fx['systemCarrier'] else '正式場景候選'),'依分區與距離選取',id
 if set(byobj[id])&ph:return '碰撞用途','不單獨繪製',id
 raise ValueError(x)
for x in led:
 cat,desc,mid=objrole(x);paths=set(byobj[mid])
 leg.append([x['id'],x['object'],cat,desc,x['raw'],x['instances'],mid,len(paths&sc),len(paths&mod),len(paths&ph),len(paths&alt),concat(x['routes']),concat(x['reasons'])])
write('Objects.csv',['物件 ID','母檔名稱','分類','核對結果','原始點','有效放置','對照 ID','靜態及載體路徑','原型路徑','碰撞路徑','替代遠景路徑','原始分類','原始匯出原因'],leg)
print('objects',collections.Counter(x[2] for x in leg))
def geom(f):
 d=g[f];id=d['source']
 if f in alt: return '防裂改用近景','protectTerrainBorders=1'
 if id=='O1430':return '烘焙生長面','Meadow.json 與 .hvgrass'
 if id=='O0896':return '停用重複碰撞','O1246 橋面取代'
 if id=='O0674':return '未放置原型','原型集合未開放渲染'
 if id in fframe:return '主體取代框架',fframe[id]+' → '+frames[fframe[id]]['visualSource']
 if id=='O1939' and any((f,j) in loss for j in range(len(d['materials']))):
    n=sum(loss.get((f,j),0) for j in range(len(d['materials'])))
    return ('反射板整檔過濾'if n==d['triangles']else '反射板部分過濾'),('碰撞' if f in ph else '顯示')+'剔除 '+str(n)+' 面'
 if f in mod:return ('原型兼碰撞' if f in ph else '放置或草地原型'),id
 if f in sc:return ('特效載體'if d['domain']=='Carrier' else '靜態繪製候選'),id
 if f in ph:return '碰撞用途',id
 raise ValueError(f)
meshrows=[]
for f in sorted(g):
 d=g[f];cat,note=geom(f)
 meshrows.append([f,d['source'],d['domain'],cat,note,d['triangles'],sum(loss.get((f,j),0)for j in range(len(d['materials']))),int(f in sc),int(f in mod),int(f in ph),int(f in alt),concat(d['materials']),concat(d['channels']),d['sha256']])
write('Meshes.csv',['遊戲內路徑','來源 ID','用途','現況','依據','三角面','湖面剔除面','靜態或特效候選','原型候選','碰撞候選','防裂取代','材質','頂點通道','檔案 SHA-256'],meshrows)
print('meshes',collections.Counter(x[3] for x in meshrows))

