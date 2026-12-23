"""Reconcile unfiltered scene evidence. Reject incomplete or mismatching acceptance gates."""
from pathlib import Path
import json,hashlib,collections,os,sys,csv,zipfile,statistics
import numpy as np
from PIL import Image
T=Path('test');E=Path('E');V=E/'Validation';P=E/'work/blender-v78'
def read(n):return json.loads((T/(n+'.json')).read_text())
def hashfile(p):
 with p.open('rb')as f:return hashlib.file_digest(f,'sha256').hexdigest()
def digest(o):return hashlib.sha256(json.dumps(o,ensure_ascii=False,sort_keys=True,separators=(',',':')).encode()).hexdigest()
def dump(f,o):f.write_text(json.dumps(o,ensure_ascii=False,indent=1))
def same(d,k):
 a=[digest(r[k]) for r in d.values()]
 assert len(set(a))==1,(k,a)
 return a[0]
def pct(a,b):return round((1-b/a)*100,4)
def sumcost(v,k):return sum(c for n,c in v['cost'].items() if k in n)
def num(x):return f'{x:,}'
def memory(x):return round(x/1024,1)
modes=['B','F','A']
plan=read('plan');bank=read('bank');removed=read('cleaned');controls=read('wire')
inputs=read('inputs');master=E/'Hidden_Village_Scene_Light.blend';external=E/'lib/Hidden_Village_Derived_LOD.blend'
dep=json.loads(Path('base/Validation/B4_4B_Plant_Provenance_Audit.json').read_text())
for k in ['B_files','C_files']:
 for fn,row in dep[k].items():assert hashfile(E/fn)==row['sha256'],fn
for name,meta in inputs.items():
 if name=='master':continue
 p=next(d/name for d in [Path('upload'),Path('inputs'),Path('.')] if (d/name).is_file())
 assert hashfile(p)==meta['sha256']
def fileset(fmt):return {k:read(fmt%k)for k in modes}
M=fileset('%s-measure');R=fileset('Routes%s');S=fileset('%s-safe');G=fileset('survey%s')
B=M['B'];F=M['F'];A=M['A'];pre=read('Pre-measure')
assert B['sha256']==inputs['master'] and F['sha256']==A['sha256']==hashfile(master)
checks={k:same(dict(**M,Pre=pre),k)for k in ['objs','ev','order','b3','weather']}
checks['forceMappedInstances']=same(dict(B=B,pre=pre,F=F),'ins')
assert len(B['objs'])==2312 and len(B['weather'])==81
assert len(removed)==len(plan['full'])==17 and all(x['equal']for x in read('anchors').values())
assert all(m['all']==249346 and not m['missing'] and not m['missingIDs'] and not m['stats']['packed']for m in M.values())
assert not bank['fail'] and len(bank['entries'])==44 and len(controls)==79
assert all(not s['badLinks'] and not s['missingDrivers'] for s in S.values())
assert all(G[k]['default']==1 for k in ['A','F'])
assert len(S['B']['liveRain'])==6
for k in ['objectSlots','liveRain','views','lodInfo','externalRayTargetSHA','textures']:checks[k]=same(S,k)
for k in ['routes','locations','objects']:checks[k]=same(R,k)
assert R['B']['walkPoints']==28994 and R['B']['samples']==30146 and R['B']['doors']==128
order=Path('base/Validation/data/B3_order.csv')
rows=list(csv.DictReader(order.open(encoding='utf-8-sig')))
assert len(rows)==483
import re
# Collection Info uses a case-insensitive natural numeric ordering for Pick Instance.
def natural(x):return [int(v) if v.isdigit() else v.lower() for v in re.split(r'(\d+)',x)]
picks={c:sorted(names,key=natural)for c,names in B['order'].items()}
for r in rows:
 assert sorted(B['order'][r['collection']])[int(r['alphabetical'])]==r['object']
 assert B['order'][r['collection']][int(r['storedIndex'])]==r['object']
 assert picks[r['collection']][int(r['actualPick'])]==r['object']
pin=B['ev']['BroadleafPlantain_Stems'];assert pin['f']==1422
for name in B['othermods']:
 if name not in controls:assert B['othermods'][name]==A['othermods'][name]==F['othermods'][name],name
for name,h in controls.items():
 for variant in h['variants']:
  assert variant[0] in plan['hosts'][name]['prototypes']
  if h['kind']=='C':assert variant[1:]==plan['full'][variant[0]]['names']
  else:assert variant[1]==variant[0]
assert len(F['evaluatedPrototypeGeometry'])==79
validations={}
for name,h in controls.items():
 sigs=F['evaluatedPrototypeGeometry'][name];expected=[]
 for variant in h['variants']:
  old=variant[0]
  if h['kind']=='C':expected.append(plan['full'][old]['sha'])
  else:expected.append(next(v['srcSig']for v in bank['entries'].values()if old in v['prototype']))
 assert all(v['sig'] in expected for v in sigs.values()),name
 assert sum(v['samples']for v in sigs.values())==B['ins'][name][0]
 validations[name]=dict(signatures=sigs,baselineAndForceInstanceHash=B['ins'][name][1])
mats=sum(len(v['levels'])for v in bank['entries'].values())
dmax=max(r['bboxError']for d in bank['entries'].values()for r in d['levels'])
assert dmax < 1.e-6
labels=[('跨谷水橋全景','跨谷水橋'),('東北巨木林南緣','巨木林'),('靜湖與細溪河口','靜湖河口'),('村落核心古建屋脊','村落核心'),('西側櫻花道','櫻花道'),('茶園近中遠景','茶園'),('南側野花原野','南側原野')]
result=dict(version='v78-B4.4E-1',blender='4.3.2',frame=1,scope='Blender only',inputs=inputs,master=dict(bytes=master.stat().st_size,sha256=hashfile(master),mode=1,libraries=F['libraries']),bankFile=dict(bytes=external.stat().st_size,sha256=hashfile(external),objects=mats),equivalence=dict(sceneObjects=2312,meshes=len(B['ev']),actualInstances=249346,scatterers=len(controls),matrixMaxAbsError=0,geometryMaxAbsError=0,method='SHA256 over local positions, triangle indices, material indices, corner normals, UVs and effective slots, plus sorted float32 world matrix multisets by host. Same local vertices and matrices imply identical evaluated world positions. No expansion bake.',digests=checks,sourceSignatureFields=['xyz','triangle_vertex_indices','material_indices','corner_normals','uv0','effective_materials'],preDeleteVerified=True,authoringTransforms=read('anchors'),prototypeCheck=validations,plantain=dict(indexZeroBased=2237,realGeometry=pin),objectsAndInstances={k:{n:m[n]for n in ['all','stats','sha256','size','libraries']}for k,m in M.items()}),weather=dict(objects=81,attributes=B['weather'],dynamic=S['B']['liveRain'],maxAttributeError=0),B3=dict(slots=483,orderCSV=hashfile(order),proxies=82,unchanged=True,views=S['B']['views']),routes=dict(walks=44,walkSamples=28994,doors=128,doorSamples=1152,contactsAdded=0,contactsRemoved=0,agreement='host and probe sample index sets, frame 1, saved camera',checks=R['B']['routes']),missing_textures=0,packed=0,uniqueReferencedTextures=len(S['F']['textures']),dependenciesVerified=len(list((E/'textures').glob('*'))),bank=bank,linkedC=plan['full'],removedLocalMeshes=removed,controls=controls,modeLabels=dict(B='B4.4B_Baseline',F='Force_LOD0',A='Auto_LOD'),performance=dict(cameraData=G,units='seconds, peak resident KiB per process',method='All evaluated instances including off-camera objects, plus shown non-instance mesh triangles. No Realize Instances. Artist LODs and original culling rules retained. RSS peak is cumulative within a mode. Update timing excludes enumerating metrics. Tier counts use triangle counts and source ID. Equal L0/L1 topology is counted as L0 when indistinguishable.',views=[]))
width=read('extent');result['bushHorizontalExtent']=width
assert len(width)==20
def widthRange(j):
 w=[v for v in width.values() if v['level']==j]
 return '%.2f%% 至 %.2f%%'%(min(v['min']for v in w)*100,max(v['max']for v in w)*100)
for i,(name,short) in enumerate(labels):
 b,f,a=[G[k]['views'][i] for k in modes]
 for k in ['camera','instances','counts','static','matrix','untouched']:
  assert b[k]==f[k]==a[k],(name,k)
 for k in ['expanded','total','logical','target','cost']:assert b[k]==f[k],(name,k)
 assert sum(f['tiers'])==sum(a['tiers'])==102157
 item=dict(name=name,short=short,camera=f['camera'],instances=f['instances'],tierCounts=a['tiers'],triangles={},matricesIdentical=True,unchangedOutsideSelection=True)
 for k,m in [('total','total'),('expanded','expanded'),('target','target'),('tea',None),('WildAzalea_Stems',None)]:
  x,y=[v[m]if m else sumcost(v,k) for v in (f,a)]
  item['triangles'][k]=dict(force=x,auto=y,reduction=pct(x,y))
 result['performance']['views'].append(item)
print('Acceptance gates passed',flush=True)
if '--data' in sys.argv:sys.exit()
page=[];views=result['performance']['views'];table=[];details=[]
for i,row in enumerate(views,1):
 meta={k:read(k+'-%02d'%i) for k in 'FA'}
 for key in ['camera','world','frame','lens','engine','samples','resolution','exposure','cull']:same(meta,key)
 assert meta['A']['camera']==row['camera']
 pixels=[]
 for k in 'FA':
  fn=V/'Views'/(k+'-%02d.png'%i)
  assert hashfile(fn)==meta[k]['sha256']
  im=np.asarray(Image.open(fn).convert('RGB'),np.int16)
  assert im.shape==(540,960,3) and np.std(im)>2
  pixels.append(im)
  meta[k]['pureMagentaPixels']=int(((im[:,:,0]>=250)&(im[:,:,1]<10)&(im[:,:,2]>=250)).sum())
 delta=np.abs(pixels[0]-pixels[1])
 row['render']=meta;row['meanAbsRGB8']=round(float(delta.mean()),4);row['percentPixelsAnyDelta']=round(float((delta.max(2)>0).mean()*100),4)
 tr=row['triangles'];r=[]
 for key,label in [('total','全場三角面'),('expanded','實例展開三角面'),('target','本次植物三角面'),('tea','茶籬與茶園灌木'),('WildAzalea_Stems','野杜鵑枝葉')]:
  r.append([label,tr[key]['force'],tr[key]['auto']])
 r+=[['實例筆數',row['instances'],row['instances']],['算圖時間（秒）']+[round(meta[k]['seconds'],2)for k in 'FA'],['進程峰值（MiB）']+[memory(meta[k]['peakKiB'])for k in 'FA']]
 page.append(dict(name=row['name'],short=row['short'],drop=tr['total']['reduction'],rows=r,tiers=row['tierCounts'],meta='Cycles CPU　/　960 × 540　/　%d spp　/　固定種子 13　/　鏡頭 %.1f mm'%(meta['A']['samples'],meta['A']['lens'])))
 table.append('| '+row['name']+' | '+num(row['instances'])+' | '+num(tr['total']['force'])+' | '+num(tr['total']['auto'])+' | %.2f%% | %.2f%% | %.2f / %.2f |'%(tr['total']['reduction'],tr['target']['reduction'],meta['F']['seconds'],meta['A']['seconds']))
 details.append('| '+row['short']+' | '+num(tr['tea']['auto'])+' | '+num(tr['WildAzalea_Stems']['auto'])+' | '+' / '.join('%.2f'%G[k]['views'][i-1]['updateSec']for k in 'FA')+' | '+' / '.join('%.1f'%memory(G[k]['views'][i-1]['updatePeakKiB'])for k in 'FA')+' | '+' / '.join('%.1f'%memory(meta[k]['peakKiB'])for k in 'FA')+' |')
(V/'Views/index.html').write_text((P/'gallery.html.tpl').read_text().replace('__VIEWS__',json.dumps(page,ensure_ascii=False)))
def span(k):
 v=[r['triangles'][k]['reduction']for r in views]
 return '%.2f%% 至 %.2f%%'%(min(v),max(v))
def fileSize(p):return f'{p.stat().st_size/1e6:.2f}'
def clk(k):return round(sum(v['render'][k]['seconds']for v in views),2)
def summary():
 lines=[]
 for k,label in [('B','B4.4B'),('F','Force_LOD0'),('A','Auto_LOD')]:
  x=G[k];lines.append(f"| {label} | {x['openSec']:.2f} | {memory(x['openKiB']):.1f} | {max(memory(t['updatePeakKiB']) for t in x['views']):.1f} |")
 return '\n'.join(lines)
verdict=(P/'review.md').read_text()
result['renderReview']=verdict
result['performance']['renderSeconds']={k:clk(k) for k in 'FA'}
result['performance']['renderSettings']=dict(engine='Cycles CPU',seed=13,bounces=3,transparent=12,adaptive=False,denoise=False,threads=6,samples=meta['F']['samples'],resolution=[960,540],visibility='No extra render culling')
dump(V/'B4_4E1_LOD_Audit.json',result)
report=f"""# 隱村 v78-B4.4E-1 ｜ 植被分級與回歸測試

## 開啟與使用

把新 A 包、原 B 包和原 C 包解壓至同一個空白目錄。只開啟根目錄的 `Hidden_Village_Scene_Light.blend`，不要讓舊版 A 覆蓋它。主檔 {fileSize(master)} MB，隨附外庫 {fileSize(external)} MB。B、C 及貼圖不重複打包。完整圖像請開啟 [七機位滑桿與並排對照](Views/index.html)。

在場景自訂屬性將 `HV_Flora_LOD_Mode` 設為 `0` 可鎖定本次 79 組散佈器的近景模型。存檔預設 `1`，依活動相機切換。自由旋轉視窗不會移動活動相機。此開關不會強制樹木、天氣或其他既有系統切換。

## 範圍與結果

- 35 個完整模型散佈器共 5,760 筆實例接到 C 庫的 17 款三層模型。清理前先比對全場，移除 17 份重複 Mesh 共 144,621 面。原型物件、變換與收藏位置仍在，資料指向 C 庫 L0。保留隱藏原型的 Object Info 變換引用，避免 Blender 省略其評估。
- 41 個 06／07 散佈器及 3 個適配茶叢散佈器使用原有 LOD0。依 44 份實際網格建成 88 份立體中遠景模型。茶園 12 個物件共用 9 份適配來源，另有 1 份杜鵑。原三角面數 48,543 至 74,267，中景 3,469 至 3,470，遠景 583 至 584。所有衍生網格相對來源的局部包圍盒最大誤差 {dmax:.3g} m。
- 草本及灌木一般分別在 28／85 m 與 40／120 m 切換。15 個使用 C 庫正交遠景片的批次把第二門檻延後到 175 或 210 m。適配植物不使用交叉片。依根點位置在切換線前後 2 m、5 m 內錯開換層，沒有同株重疊繪製。保留舊有可見範圍，原本不剔除的散佈器於更遠處仍用 LOD2。
- B3 三層各 161 個槽位和 82 個碰撞代理的順序一致。未另改藥草店 12 盤、Held_1311、缺證區、樹冠、靜態建築與地形。車前草第 2237 號點（從 0 起算）鎖定原型，路緣 1,422 面的幾何、UV、法線、色彩與材質摘要在三態相同。
- 未執行 B4.4C、B4.4D 或 Unity 工程。B、C 內容與檔案雜湊已核對。

## 等價證據

存檔機位第 1 影格有 2,312 個場景物件、2,197 份評估網格及 249,346 筆實例。近景鎖定模式與基準的物件及實例矩陣逐位吻合。逐原型核對座標、三角索引、角法線、UV、材質索引與有效材質槽，再按宿主比對完整矩陣多重集合。兩者共同保證相同的世界頂點，未實體化全場數億面。

對照七個機位，各自的實例筆數和世界矩陣均不變。茶園觀察相機僅在驗收時建立，該視角原本就有 249,555 筆實例。比較時按機位配對。44 條路線 28,994 點及 128 個門口 1,152 點，以宿主及取樣點比對接觸集合，無新增或減少。81 個 AW4 遮蔽物件逐屬性資料雜湊相同。兩台相機各三影格的雨滴測試一致。B、C 共 140 個貼圖檔均核對原有 SHA-256，實際引用的 {len(S['F']['textures'])} 份不同貼圖均可解碼。缺圖及內嵌檔案皆為 0。

## 三角面與原生算圖

七機位全場展開面數下降 **{span('total')}**，其中這次接線的 102,157 筆實例下降 **{span('target')}**。統計含畫面以外的實例，全場另計非實例可見網格。全場面數與逐幀時間的關係會受到材質、遮蔽、光線追蹤和記憶體等因素影響。

| 機位 | 實例數 | 鎖定全場面數 | 自動全場面數 | 全場降幅 | 本批降幅 | 算圖秒數（鎖定 / 自動） |
|---|---:|---:|---:|---:|---:|---:|
{chr(10).join(table)}

七張合計，鎖定 {clk('F'):.2f} 秒，自動 {clk('A'):.2f} 秒。本次 Auto 總時間相對鎖定模式變化 {(clk('A')/clk('F')-1)*100:+.2f}%。每張各測一次，計入 Cycles 場景準備與 PNG 寫出。每個模式獨立進程，依序測試茶園、原野與前五個機位。Cycles CPU，960 × 540，{meta['A']['samples']} samples，固定種子 13，無降噪。數值為本機實測，不推算遊戲 FPS。

## 記憶體與依賴圖

| 模式 | 開檔秒數 | 開檔峰值 MiB | 七機位更新峰值 MiB |
|---|---:|---:|---:|
{summary()}

鎖定模式茶籬與茶園為 55,693,969 面，杜鵑枝葉為 58,448,129 面。下表每組雙值均依「鎖定 / 自動」排列。RSS 為進程執行至該點的累計高水位，不能當作單一機位額外配置。開檔後才可切換模式，兩次新版開檔都先以預設值載入。依賴圖時間不含逐實例雜湊。四個 C 庫原型的 L0 與 L1 面數相同，無法從幾何區分時，分布表合併計入 L0，不影響面數。

| 機位 | 自動茶園 | 自動杜鵑枝葉 | 更新秒數 | 更新峰值 MiB | 算圖峰值 MiB |
|---|---:|---:|---:|---:|---:|
{chr(10).join(details)}

## 畫面判讀與限制

額外以 5° 為間隔，量測 9 份茶叢及 1 份杜鵑在 36 個方向的水平投影寬度。相對 LOD0，中景範圍為 {widthRange(1)}，遠景為 {widthRange(2)}。此項檢查涵蓋斜向輪廓，不代表每片葉子的透明遮蓋率。

{verdict}

## 相依檔案

| 原始壓縮包 | SHA-256 |
|---|---|
"""+''.join('| '+k+' | `'+v['sha256']+'` |\n'for k,v in inputs.items()if k.endswith('.zip'))+'\n詳見 [JSON 驗收紀錄](B4_4E1_LOD_Audit.json) 與 [重建說明](../work/blender-v78/README.md)。\n'
(V/'B4_4E1_Summary.md').write_text(report)
