"""Crosswalk every original entry to geometry, code or an explicit non-runtime role.
Presence, reachability and observed rendering are intentionally separate facts."""
from CheckVillageInventory import *
import re,sys
snapshot=load(out/'HashSnapshot.json')
rows=read_inventory()
after='--after' in sys.argv
report=out/('HiddenVillage-Usage.csv' if after else 'HiddenVillage-Baseline.csv')
def index(d):
    out=collections.defaultdict(list)
    for k,v in d.items():out[v].append(k)
    return out
hashes=index(snapshot['compiled'])
dll=(build/'Managed/Assembly-CSharp.dll').read_bytes()
if not after:assert hashlib.sha256(dll).hexdigest()==snapshot['binary']['Managed/Assembly-CSharp.dll'], 'Recheck current build first'
def data(n,assembly=world):return load(assembly/n)
idx=load(resources/'HVSurfaceIndex.json')
scene=load(resources/'HVSceneLight.json')
materials=data('E2/Materials/Material_Rebuild_Spec.json')
spec=materials['materials']
files=data('E3_Binary/Vertex_Channel_Manifest.json')['files']
roles=data('E3_Binary/Render_Ownership_Manifest.json')['files']
images=data('E3_Binary/Material_Inventory.json')['images']
table=data('E3_Binary/Global_String_and_Family_Table.json')
fx=data('E2/Streaming/Dynamic_FX_Emitters.json')
grass=data('E2/Streaming/Grass_System_Data.json')
reg=data('E1/Colliders/Registry.json')
proxies=reg['treeProxies']
physical={x for v in reg['world'].values() for x in v['chunks']}
solid=set(reg['instanceFamilyToPrototype'].values())|{v['proxy'] for v in reg['structuralFrames'].values() if v.get('proxyActive',True)}
models=data('Resolved_Models.json')['models']
slots={v['old'][:-5]:v for v in data('E2/Config/B3_Slot_Override_Manifest.json')['slots']}
sourcezip={int(row[0][2]):source/row[1] for row in rows}
def zjson(pkg,n):
    with zipfile.ZipFile(sourcezip[pkg])as z:return json.loads(z.read(n))
canopy=zjson(3,'Unity/Interaction/Canopy.json')['models']
under=zjson(3,'Unity/Interaction/Understory.json')['models']
names={i+1:f['species']for i,f in enumerate(table['families'])}
active={f for fam in table['families'] for n in fam['models']for f in table['models'][n-1]['paths']}|{f for f,u in roles.items() if u['visible'] or u['source']in fx['systemCarrier']}|{f for m in table['models']if m['id']in grass['prototypes'].values()for f in m['paths']}
keys={k for f in active for k in files[f]['materials']}
used_im={im for k in keys for im in spec[k].get('images',[])}
used_shas={images[im]['sha256']for im in used_im}
all_shas={i['sha256']for i in images.values()}
imnames=index({im:i['sha256']for im,i in images.items()})
special={grass[k]['sha256'] for k in ('mask','ground')}
ground=index({p.name:filehash(p)for p in resources.glob('*.png')})
manifest=data('E3_Binary/Manifest.json')
assert all(snapshot['world']['E3_Binary/'+k]==v for k,v in manifest['files'].items())
assert all(snapshot['world'][f]==files[f]['sha256'] for f in files)
assert set(roles)==set(files) and all(k in idx['routes'] for k in active)
assert all(set(idx['sourceImages'].get(k,[]))==set(spec[k].get('images',[])) for k in keys)
assert len(slots)==483 and len(active)==2888 and len(keys)==701 and len(used_im)==109
cs={p.name:p.read_text('utf8') for p in assets.rglob('*') if p.suffix in ['.cs','.hlsl','.shader']}
def where(name, token):
    assert name in cs,(name,token)
    match=next((i+1 for i,t in enumerate(cs[name].splitlines()) if token in t),None)
    assert match,(name,token)
    return name+' L'+str(match)
draw=where('HVWorldStreamer.cs','void LateUpdate')+' → '+where('HVAssetCache.cs',' Mesh Upload')+' → '+where('HVInstancedRenderer.cs','void Draw')
phys=where('HVPhysicsPlan.cs','foreach(var uri in tile.physics)')+' → '+where('HVPhysicsStreamer.cs','void Attach')
leaf=where('HVSurfaceCommon.hlsl','v.uv3.x')
mat=where('HVSurfaceBinder.cs','Task<Material> Resolve')
cell=where('HVCellReader.cs','WorldMatrices.f32')
env=where('HVSceneLight.cs','Resources.Load<TextAsset>')
weather=where('HVDynamicFXManager.cs','void Render')
meadow=where('HVMeadowData.cs','Grass_System_Data.json')+' → '+where('HVMeadowRenderer.cs','void Render')
world=where('HVLandmarkAndWaterManager.cs','Registry.json')
for name in ['HVWorldStreamer','HVAssetCache','HVInstancedRenderer','HVPhysicsPlan','HVPhysicsStreamer','HVSceneLight','HVMeadowData','HVEmitterData','HVDynamicFXManager','HVSurfaceBinder','HVCellReader']:
    assert name.encode()in dll,name
def mesh(path):
    f=files[path]; v=roles[path]; tag=f['domain']; oid=f['source']
    if tag=='Physics':return ('碰撞來源' if path in physical else '待查碰撞',oid,phys)
    if tag=='Proxy':
        if oid in solid:return '碰撞代理',oid,phys
        assert oid=='O0896';return '原規格停用','Frame1261 與現有橋體 O1246 重複',where('HVLandmarkAndWaterManager.cs','Bridge guard')
    if path in active:
        return ('特效承載' if tag=='Carrier' else '分區繪製候選',oid+' / '+tag+' / '+str(v.get('layer') or v.get('cell')or'模型')+' / '+str(len(idx['routes'][path]))+' 材質槽',meadow if oid in grass['prototypes'].values() else draw)
    if tag=='Carrier':
        assert oid=='O1430';return ('母檔已烘焙草地生長面' if after else '散布面改寫待補'),oid+' / 只作生長面，避免重複地面',meadow
    if oid in solid:return '物理模型',oid,phys
    return '無現行放置引用',oid+' / '+str(v.get('domain')),'Global_String_and_Family_Table.json / Registry.json'
def texture(h,name):
    details=' / '.join(imnames.get(h,[]))
    if h in ground or h in special:return '地表資源',details+' / '+','.join(ground.get(h,[])),meadow+' / HVAtmosphere.LoadGround'
    if h in used_shas:return '作用中材質引用',details,mat
    if h in all_shas:return '未用材質的備用貼圖',details,'Material_Inventory.json / Material_Rebuild_Spec.json'
    return '無作用中材質引用',name,'B3 / Parameters.json 與 E2 現行材質引用'
def find(n,h,i):
    file=Path(n); suffix=file.suffix;name=file.name
    if not h:return '目錄','封包結構',''
    if i==3 and suffix in {'.jpg','.png'}:
        alias=[k for k in used_im if k.endswith('|'+name)]
        if alias:return '現行同名貼圖引用',' / '.join(alias)+' → '+' / '.join(images[v]['file']for v in alias),mat
        if name=='2108cfcb07ed1e7d.png':
            assert 'Hidden_Village_Trees_Bank|107965d51b13d0ca.png' in spec['Hidden_Village_Trees_Bank|B3 wood plum']['images']
            return 'B3 舊材質已替換','B3 wood plum 採用 107965d51b13d0ca.png','E2/Materials/Material_Rebuild_Spec.json / '+mat
    if i in (1,2,3) and suffix in {'.jpg','.png'}:return texture(h,name)
    if n in files:return mesh(n)
    if i==3 and n.startswith('Unity/Models/'):
        k=n[6:].rsplit('.',1)[0]; row=slots[k]
        assert row['binSHA' if suffix=='.bin' else 'gltfSHA']==h,n
        oid=row['resolved'];paths=models.get(oid,[])
        route=row['effectiveRoute']+' / '+str(oid)+' / '+' | '.join(paths)
        if any(f in active for f in paths):return 'B3 現行模型對應',route,draw
        if oid in solid:return 'B3 碰撞對應',route,phys
        if row['model'] in reg['structuralFrames']:
            src=reg['structuralFrames'][row['model']]
            assert not src['spawnVisual']
            return '依結構框架規格不再放置',route+' / 場景主體 '+str(src['visualSource']),world
        return '原型未獨立放置',route,'B3_Slot_Override_Manifest.json / Global_String_and_Family_Table.json'
    if i==3 and n.startswith('Unity/Colliders/'):
        key=file.stem.removesuffix('_Solid')
        oid=proxies.get('COL.'+key)
        if not oid: return '待查碰撞代理',key,world
        return ('E1 現行碰撞對應' if oid in solid else '原規格停用'),oid+' / '+'|'.join(models[oid]),world+' / '+phys
    if suffix=='.blend':
        assert snapshot['blender'].get(n)==h
        if name=='Hidden_Village_Weather_Collider.blend':
            return '備用遮雨資料','依 rainContact.use 採 HV44，排除備份 AW4','E2/Streaming/Dynamic_FX_Emitters.json'
        if name=='Hidden_Village_Static_Geometry.blend' and after:return '母檔靜態幾何及降雨判定','HV44 / 2,772,528 個三角形','ReadContact.py → InstallWeatherTiles.py → '+where('HVRainMap.cs','float First')
        if name=='Hidden_Village_Scene_Light.blend' and after:return '母檔環境及程序草地','GN_Meadow / 10,310,722 個最高密度候選點','BakeMeadow.py → '+meadow+' / '+env
        return 'Blender 母檔或連結庫','對應本機原檔及匯出的 E1／E2 資料','SourceAssets/HiddenVillage/Blender/'+n+' / '+env
    if n.startswith(('Validation/','Unity/Validation/')) and not n.startswith('Validation/Contracts/'):return '驗證與稽核資料',name,'供匯出檢查或回歸驗證'
    if i==3:
        if name in ('Understory.json','Canopy.json','Channels.json'):
            if after and name=='Canopy.json':return '樹冠遮雨和滴水','91 款 / 103 個家族 / 1,444 個滴水位置',where('HVBiomes.cs','public void Gather')+' → '+where('HVDynamicFXManager.cs','biome.Throughfall')+' / '+where('HVDynamicFXManager.cs','void Drips')
            if after and name=='Understory.json':return '林下植物接觸','42 款 / 49 個家族 / 7 款經 E2 改名',where('HVBiomes.cs','void Bind')+' → '+where('HVInstancedRenderer.cs','biome.Bind')+' → '+where('HVSurfaceCommon.hlsl','float bend=touch')
            if after and name=='Channels.json':return '頂點資料接入','UV3.y 相對高度，UV4.x 長苔權重',where('HVSurfaceCommon.hlsl','v.uv3.y,v.uv4.x')+' / '+where('HVSurfaceCommon.hlsl','float hold=i.plantData.y')
            return ('整合至環境系統' if after else '未使用或只用部分欄位'),name,leaf+' / '+weather
        if name in ('Parameters.json','AssetFamilies.json','Semantics.json'):
            return '沿用現行材質或家族定義',name,'E2/Config/B3_Slot_Override_Manifest.json / '+mat
        if '/Streaming/' in n:return '舊版散布資料','現行 E2 世界矩陣與 E1 碰撞註冊表優先',cell+' / '+world
        if '/Pilot/' in n:return '示範樣區','全村模式不重複產生局部範例','Diagnostic_Slices.json'
        return '匯入工具或文件',name,'B3 原始封包'
    if i in (4,5):
        if name=='Surface_Index.json':return '匯出索引','現由 E3_Binary/Render_Ownership_Manifest.json 表示',draw
        if name in ['Landmark_Dependencies.json','Chunks_Index.json','Registry.json','Dynamic_FX_Emitters.json']:
            if after and name=='Dynamic_FX_Emitters.json':return '粒子、路線、門及降雨判定','8 組 / 9,833 筆，接入品質篩選與碰撞飛沫',where('HVEmitterData.cs','Dynamic_FX_Emitters.json')+' → '+weather+' / '+world
            return '分區或環境資料',name,where('HVLandmarkAndWaterManager.cs',name)+(' / '+weather if name=='Dynamic_FX_Emitters.json' else '')
        if name=='Grass_System_Data.json':return ('母檔草地與分區' if after else '草地散布待補'),name,meadow
        if name=='Material_Rebuild_Spec.json':return '材質與節點轉換','Unity 著色器實作，程序噪音仍為近似',mat+' / '+where('HVSurfaceIndex.cs',name)
        if name=='Tree_Species_Swap_Map.json':return '選用樹種設定',name,where('HVTreeRules.cs',name)
        if name in ['WorldMatrices.f32','Dependency_Manifest.json']:return '分區載入或來源驗證',name,where('HVCellReader.cs',name)
        if name.endswith('_Instances.json') or n.startswith('E2/Config/'):return '轉換為 E3 分區與模型表',name,cell
        return '匯出與組裝工具',name,'E1 / E2'
    if i==6:
        if '/Assets/HiddenVillage/' in n:
            f=n.split('/Assets/HiddenVillage/')[-1]
            if name.endswith('.meta'):return 'Unity 匯入資訊',f,'原始 GUID 或專案重建資訊'
            if name=='HVSurfaceIndex.json':return '現行材質索引',f,mat
            if not (assets/f).is_file():return '工具包原始參考',f,'查同名現行實作'
            same=filehash(assets/f)==h
            if '/Editor/' in n or 'Preview' in n or 'Telemetry' in n or 'Diagnostic' in n or 'Explorer' in n or 'Survey' in n:
                return '編輯或驗證工具',f,'不視為正式遊戲必經路徑'
            return ('同版專案檔' if same else '專案調整版'),f,'Assets/HiddenVillage/'+f+(' / 組件含同名符號' if file.stem.encode()in dll else '')
        if n.startswith('Validation/Contracts/'):
            if name in ('E4_Regression_Probes.json','Diagnostic_Slices.json'):return '測試及樣區',name,'HVSurvey / HVSelection'
            return '分區合約或再編譯表',name,'E3_Binary / '+cell
        return '組裝、範例或測試工具',name,'工具包檔案，正式遊戲採用現行專案設定'
    if i==7 and name in ['doors.json','routes.json']:
        if after:return '用於附近分區載入順序',('128 個門口，涵蓋 29 格' if name=='doors.json' else '44 條路線、22,878 個原始點，涵蓋 57 格'),where('HVLandmarkAndWaterManager.cs','fx["doorsUnity"]' if name=='doors.json' else 'fx["routesUnity"]')+' → '+where('HVStreamPlan.cs','world.AccessPriority')
        return '轉換至 E2 世界資料',name,world+' / Dynamic_FX_Emitters.json'
    return '原始製作與驗證工具',name,'原始封包'
def csvfile(f,head,content):
    with f.open('w',encoding='utf-8-sig',newline='')as stream:
        w=csv.writer(stream);w.writerow(head);w.writerows(content)
    with f.open(encoding='utf-8-sig',newline='')as stream:assert sum(1 for x in csv.reader(stream))==len(content)+1
records=[]
for row in rows:
    rid,pkg,path,typ,sz,zsz,crc,h,zh=row
    group,details,evidence=find(path,h,int(rid[2]))
    records.append([rid,pkg,path,group,details,evidence,' | '.join(hashes.get(h,[])),sz,h])
csvfile(report,['來源編號','原始資料包','原始項目','專案追查分類','對應內容','程式或資料依據','先前成品相同內容路徑（僅表示打包）','來源位元組','來源 SHA-256'],records)
print('records',len(records),report.name)
print(collections.Counter(row[3]for row in records))
print('exceptions',[r[2] for r in records if r[3].startswith('待查')][:6])
