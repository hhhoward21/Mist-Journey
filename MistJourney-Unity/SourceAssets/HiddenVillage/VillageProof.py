"""Rebuild the crosswalk from the original component list and live C# test measurements."""
import sys
sys.argv.append('--after')
from TraceVillageSources import *
import struct
measure=load(out/'RuntimeRoutes.json')
assert 'PASS original C# loaders' in (out/'Exercise.log').read_text(encoding='utf-8-sig')
probed=set(measure['scene']);placed=set(measure['models']);guarded=set(measure['guardedAlternate'])
physics=set(measure['physical']);familyRows=measure['familyRows'];branches=load(resources/'HVBiomes.json')
assert not guarded.intersection(probed) and len(guarded)==284
assert placed|probed|guarded==active
assert len(familyRows)==len(table['families']) and sum(familyRows)==257271
assert len(physics)==1377 and all(q in files for q in physics)
assert not (physics & {f for f in files if files[f]['source']=='O0896'})
assert all(roles[f]['cell']+'/'+roles[f]['source'] in cs['HVEdgeGuard.cs'] for f in guarded)
assert all(v>0 for v in familyRows)
assert 'protectTerrainBorders: 1' in (root/'Assets/Scenes/SampleScene.unity').read_text(encoding='utf-8-sig')
assert 'WeatherTiles' in cs['HVWorldBuild.cs'] and 'ValidatePayload(root)' in cs['HVWorldBuild.cs']
def namepaths(oid):return models.get(oid,[])
def record(i):
    rid,archive,path,cat,detail,proof,previous,sz,h=i
    kind=Path(path).suffix
    evidence=[]
    flags=[]
    if path in files:
        if path in probed:evidence.append('分區測試有請求')
        if path in placed:evidence.append('已放置家族或 8 組草叢的模型路徑')
        if path in physics:evidence.append('碰撞計畫有請求')
        if path in guarded:
            cat='防裂縫時使用近景替代'
            detail=roles[path]['cell']+' / '+roles[path]['source']+' / 原版遠景切換測試已通過'
            proof=where('HVLandmarkAndWaterManager.cs','site.guarded=')+' / '+where('HVEdgeGuard.cs',roles[path]['cell']+'/'+roles[path]['source'])
            evidence.append('開啟防裂縫時不單獨請求')
        if files[path]['source']=='O1430':evidence.append('母檔原始生長面參與草地烘焙，不另畫一層地形')
        elif files[path]['domain']=='Prototype' and path not in placed|physics:
            tag=next((name for name,fr in reg['structuralFrames'].items() if any(f['assetID']==files[path]['source']and f['model']==name for f in slots.values())),None)
            if tag:
                cat='框架視覺已由場景主體取代';detail=tag+' → '+str(reg['structuralFrames'][tag]['visualSource'])
                proof=world
            else:cat='未放置的原型';detail+=' / 無家族放置或碰撞註冊'
        if path in active and 'TEXCOORD_4' in files[path]['channels']:flags.append('相對高度與長苔通道')
        if '_WATERPATH'in files[path]['channels']:flags.append('沿用指定 Village flow metres 的 UV'+str(files[path]['flow'])+'，原始 _WATERPATH 保留')
        if not evidence:evidence.append('已由遊戲解碼器驗證，未排入正式繪製或碰撞')
    elif path.startswith('Unity/Models/'):
        slot=slots[path[6:].rsplit('.',1)[0]]
        if any(f in placed for f in namepaths(slot['resolved'])):evidence.append('E2 轉向後有模型家族引用')
    elif path.startswith('Unity/Colliders/'):
        oid=proxies['COL.'+Path(path).stem.removesuffix('_Solid')]
        if any(f in physics for f in namepaths(oid)):evidence.append('對應現行碰撞計畫')
    elif path.startswith('Unity/Interaction/') or path.endswith('Wind/Channels.json'):
        if not path.endswith('Semantics.json'):evidence.append('家族與資料表核對通過，畫面待驗證')
    elif kind.lower() in ('.jpg','.png') and rid[2] in '123':
        evidence.append('已核對貼圖名稱、雜湊與現行材質表')
    elif kind=='.blend':evidence.append('核對母檔／連結庫雜湊，按匯出結果使用')
    elif kind=='.cs' and '/Runtime/' in path:evidence.append('已檢查現行對應檔與編譯，視執行條件使用')
    elif path.endswith('Grass_System_Data.json'):evidence.append('已解碼 195 格 / 10,310,722 點')
    elif path.endswith('Dynamic_FX_Emitters.json'):evidence.append('原始彈道樣本抽樣，位置最大誤差 0')
    elif path.endswith('_Instances.json') or path.endswith('.f32'):evidence.append('C# 讀取 257,271 筆並逐值核對世界矩陣')
    if not evidence:evidence.append('依資料依存或用途追查，未直接觀察執行')
    base=baseline[rid]
    before=base[3]
    if rid[2]=='3' and path.startswith('Unity/Textures/'):before='舊版檔案雜湊對應，另查現行材質名稱'
    if flags:detail+=' / '+' / '.join(flags)
    return [rid,archive,path,before,cat,detail,proof,' / '.join(evidence),previous,sz,h]
with (out/'HiddenVillage-Baseline.csv').open(encoding='utf-8-sig',newline='')as f:
    baseline={row[0]:row for row in list(csv.reader(f))[1:]}
full=[record(r)for r in records]
assert len(full)==len(baseline)==5731 and not any(r[4].startswith('待查')for r in full)
csvfile(report,['來源編號','原始資料包','包內路徑','修改前分類','目前專案分類','對應或排除原因','現行程式及來源依據','CLI 追查或載入測試（未驗證實機畫面）','先前 EXE 相同內容路徑（不代表現行版本）','位元組','來源 SHA-256'],full)
print('crosswalk',collections.Counter(r[4]for r in full).most_common(12))
