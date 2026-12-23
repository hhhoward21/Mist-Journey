"""Per-resource evidence and the exact world matrix use ledger."""
from VillageProof import *
from collections import Counter,defaultdict
items=[]
refs={v[2]:v[0]for v in rows}
def add(group,path,identity,kind,value,proof):
    items.append([group,refs.get(path,path),identity,kind,value,proof])
fxpath='E2/Streaming/Dynamic_FX_Emitters.json'
materialpath='E2/Materials/Material_Rebuild_Spec.json'
def detail(key):return ' | '.join(map(str,key))
for section in ['Canopy','Understory']:
    orig=zjson(3,'Unity/Interaction/'+section+'.json')['models']
    count=0
    for name,prof in branches[section].items():
        assert all(orig[name][k]==v for k,v in prof.items() if k!='families')
        total=sum(familyRows[j]for j in prof['families']);count+=total
        add('樹冠' if section=='Canopy' else '林下植株','Unity/Interaction/'+section+'.json',name,
            '家族與放置記錄已核對',str(total)+' 個實例 / '+detail(table['families'][j]['species']for j in prof['families']),
            'HVBiomes.Gather / HVDynamicFXManager.Drips' if section=='Canopy' else 'HVBiomes.Bind / HVSurfaceCommon.hlsl')
        for idxsite,point in enumerate(prof.get('dripSites',[])):
            add('葉面滴水位置','Unity/Interaction/Canopy.json',name+' #'+str(idxsite),'原始模型局部座標',detail(point),'依實例矩陣轉換，僅降雨或餘滴且接近鏡頭時繪製')
    assert count=={'Canopy':59478,'Understory':107019}[section]
for i,f in enumerate(table['families']):
    add('分區家族','E2/Config/Instance_Families.json',str(i)+' '+f['species'],'已由實際分區檔讀取',str(familyRows[i])+' 筆 / '+detail(f['LOD']),'HVCellReader / HVInstancedRenderer.Draw')
for s in slots.values():
    add('B3 模型槽位','E2/Config/B3_Slot_Override_Manifest.json',s['name'],s['effectiveRoute'],str(s['resolved'])+' / '+detail(namepaths(s['resolved'])),s['old'])
uses=defaultdict(set);imageuse=defaultdict(set);profiles=defaultdict(set);maps=defaultdict(set)
for meshfile in active:
    for i in idx['routes'][meshfile]:
        v=idx['variants'][i]
        k=v['key'];uses[k].add(meshfile);profiles[k].add(v['family']+' / '+str(v.get('finish',0)))
        for u in v.get('maps',{}).values():
            if isinstance(u,str):maps[k].add(u)
for k,spec0 in spec.items():
    matched=uses[k]
    if matched:
        assert k in keys
        for name in spec0.get('images',[]):imageuse[name].add(k)
    live=matched-guarded
    state='選取路徑有引用' if live else '防裂縫關閉時引用' if matched else '無目前放置的材質引用'
    add('材質',materialpath,k,state,str(len(live))+' 份模型 / '+detail(sorted(profiles[k]))+' / '+detail(sorted(maps[k])),'HVSurfaceBinder.Resolve / HVSurfaceCommon.hlsl' if matched else 'E2 原始規格保留')
for n,e in images.items():
    assert snapshot['world'][e['file']]==e['sha256']
    add('貼圖別名',materialpath,n,'材質引用' if imageuse[n] else '無直接材質引用',e['file']+' / '+str(len(imageuse[n]))+' 個材質',e['sha256'])
for m,n in idx['finishGroups'].items():add('程序表面',materialpath,m,'已轉譯，程序噪音近似',n,'HVSourceFinishes.hlsl')
for k,v in idx['effects'].items():add('特效材質',materialpath,k,'已綁定參數',detail(v),'HVSurfaceBinder.ApplyEffect / HV_Droplets.shader')
for k,v in fx['emitters'].items():
    count=len(v['positionsUnity']);quality=branches['quality'][k]
    add('粒子系統',fxpath,k,'C# 已讀取；顯示依天氣和距離',str(count)+' 個來源點，低品質保留率 '+str(round(quality,2)),'HVEmitterData / HVDynamicFXManager.Render')
for k,v in fx['routesUnity'].items():add('原始路線',fxpath,k,'用於分區優先順序',str(len(v))+' 個來源點','HVLandmarkAndWaterManager.routeTiles / HVStreamPlan.Evaluate')
for j,(location,axis)in enumerate(fx['doorsUnity']):add('門口位置',fxpath,'Door '+str(j),'用於附近分區優先順序',detail(location)+' / '+detail(axis),'HVLandmarkAndWaterManager.doorTiles / HVStreamPlan.Evaluate')
for k,v in fx['worldControls'].items():
    what=v['source']['kind'];state={'LIGHT':'母檔燈光設定','LIGHT_PROBE':'預設停用的反射平面','CAMERA':'構圖參考，遊戲保留 Aaron 鏡頭','EMPTY':'製作輔助，未當作可見模型重複放置'}.get(what,what)
    add('場景控制物件',fxpath,k,state,what,'HVSceneLight / AdventurePlayer.Village')
for k,v in scene['controls'].items():
    status='預設停用' if k=='AW_Probe' else '原始雨量 0' if k=='AW_Rain' else '已對應設定'
    label=k.removeprefix('AW_')
    if label in scene['waveGroups']:effect=where('HVSceneLight.cs','F(label)')
    else:
        effect=''
        for codeName in ['HVSceneLight.cs','HVSurfaceIndex.cs','HVAtmosphere.cs']:
            for term in ['"'+k+'"','"'+label+'"']:
                if term in cs[codeName]:effect=where(codeName,term);break
            if effect:break
        if not effect:status='尚未找到直接程式對應'
    add('母檔控制參數','Hidden_Village_Scene_Light.blend',k,status,str(v),effect)
for k,g in scene['waveGroups'].items():add('水波群組',materialpath,k,'現行水材質使用',str(g['drive']),'HVSceneLight.SetWater')
for k,g in scene['waterMaterials'].items():add('水體材質',materialpath,k,'水體設定對應',detail(g['waves']),'HVSceneLight.SetWater / HV_WaterSuite.shader')
for cat,key,source0 in [('雨滴接觸','Rain','lib/Hidden_Village_Static_Geometry.blend'),('草叢','Meadow','Hidden_Village_Scene_Light.blend')]:
    data0=data('WeatherTiles/'+key+'.json')
    for k,v in data0['cells'].items():
        add(cat+'分區',source0,k,'C# 實際讀取','索引參照 '+str(v['count']) if key=='Rain' else '候選點 '+str(v['count']),v['sha256'])
for k,v in table['cells'].items():add('原始分區','E2/Streaming/WorldMatrices.f32',k,'已驗證位置與矩陣',str(v['count'])+' 筆放置',v['sha256'])
csvfile(out/'HiddenVillage-Details.csv',['項目','來源編號','名稱或分區','分類','設定或計數','程式依據或雜湊'],items)
print('Details',len(items),'origins',Counter(r[0]for r in items))
print('Missing controls',[(r[2],r[4])for r in items if '尚未找到'in r[3]])
