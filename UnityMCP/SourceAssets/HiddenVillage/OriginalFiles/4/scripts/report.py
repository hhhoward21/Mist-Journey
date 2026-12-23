from core import *
s=get('stats');st=get('storedproof');tea=get('teaproof');G=get('geocheck');M=get('meta');W=get('world');I=get('itrace');fx=get('fx');ins=get('instresults')
r=get('collision');gaps=get('gap');m=read(out/'Dependency_Manifest.json');L=read(V/'Export_Routing_Ledger.json');man=read(cfg/'B3_Slot_Override_Manifest.json');slots=man['slots']
A=read(T/'stage2/Verification.json');done=A['measured'];S=get('sources');assert read(T/'stage2/Dependency_Manifest.json')==m
for n,h in S.items():assert sha(P('Review')/n)==h['sha256']
assert all(sha(out/n)==h for n,h in m['internal'].items())
A['manifestSHA']=sha(out/'Dependency_Manifest.json');A['payloadEntries']=len(m['internal']);A['externalEntries']=len(m['external'])
IDs=read(cfg/'Instance_Families.json');cat=read(cfg/'Prototype_Catalog.json');live={v['name']for v in IDs['hosts'].values()};disabled={z['name']for z in s if z['reason']=='DISABLED_HISTORY'}
assert set(fx).isdisjoint(live)and not disabled&live
assert all(v['routes']for v in L) and len(L)==len({v['id']for v in L})==2313
assert sum(q['raw']for q in s)==331777 and len(s)==482
assert len(slots)==483 and sum(x['storedIndex']!=x['pickIndex']for x in slots)==264
assert G['maximum']['seamPositionM']<1e-5 and G['maximum']['seamNormal']<1e-5 and not G['unmatched']and I['worldVertexErrorM']<.0005
assert all(a['added']==a['lostSupport']==a['footprintLost']==0 for a in [r['routes'],r['doors']])
assert done['meshes']==G['counts']['files']+r['world']['parts']+done['localFrameParts']+sum(s['status']=='REUSE_B3_UNITY'for s in slots)
special=[x for x in L if x['id']in ['O0789','O0687','O1430','O0847']]
assert [(x['instances'],x['tri'])for x in special if x['id']=='O0847']==[(4913,1422)]
t0=sum(x['original']for x in W if x['layer']=='LOD0');t1=sum(x['original']for x in W if x['layer']=='LOD1')
ff={k:[x['name']for x in s if x['reason']==k]for k in ['ACTIVE','DISABLED_HISTORY','FX_RENDER_ONLY']}
herb=I['herbRatios'];candidates={f['name']:f['status']for f in slots if f.get('reason')}
water=[x for x in W if x['layer']=='Surface']
hydro=[dict(id=x['source'],name=x['name'],role=x['water'],uv=obs[x['name']]['uv'],attributes=[a for a in obs[x['name']]['attributes'] if a[0].startswith('AW4_')],tri=x['tri'])for x in water]
materials=read(E2/'Materials/Material_Rebuild_Spec.json')
legacy=m['legacyTextures'];extra=[n for n,z in legacy.items()if z['required']and not z['duplicate']]
U=read(stream/'Chunks_Index.json')['cells']
validate=dict(version='v78-B4.4E-2',status='Offline data assembled and read back. Baseline route exceptions retained.',inputs=S,sourceSHARechecked=True,unity='Unity 實機效能留待 E-4 驗證',objects=dict(scene=2312,externalRainContact=1,ledger=len(L),classifications=M['routes'],unclassified=sum(not x['routes']for x in L),additionalExternal=len(obs)-len(L),mixed=special),
 instances=dict(rawPoints=sum(x['raw']for x in s),hosts=len(s),stored=st,tea=tea,cameraDiff={v['name']:v['tea']-v['stored']for v in s if v['tea']!=v['stored']},distanceGates=get('disarmed'),disabledHosts=len(disabled),fxHosts=len(fx),activeHosts=len(live),unclassifiedHosts=len(s)-sum(map(len,ff.values())),exclusionByHost=s,disabledRevived=len(live&disabled),oldPlacementsImported=False,realized=[['O0847',2237]],cameraIndependent=ins,expected=331777-64672-9833-1,sharedPositionHosts=sum(bool(v.get('coincident'))for v in s),mapping='Per-host evaluated order or verified position bijection for reordered sprays. Matrix rows taken from Blender depsgraph, not reconstructed from points.',readback=I),
 B3=dict(physical=collections.Counter(q['status']for q in slots),effective=collections.Counter(q['effectiveRoute']for q in slots),actualPickMismatch=sum(q['pickIndex']!=q['storedIndex'] for q in slots),slots=len(slots),triCountChanges=sum(q['tri']!=q['oldTri']for q in slots),scaleRejected=candidates,unexpected_legacy_fallbacks=sum(q['status'].startswith('REUSE')and not q.get('channelSchemaMatch')for q in slots),manifest='E2/Config/B3_Slot_Override_Manifest.json',structuralFrames=len(read(E1/'Colliders/Registry.json')['structuralFrames']),historicalLandmarksIndexOnly=371),
 world=dict(evaluatedSurfaces=len(set(q['source']for q in W)),sourceTriangles=sum(q['original']for q in W if q['layer']not in ['LOD1','LOD_Far']),clipped=I['layers'],b42=dict(source=t0,medium=t1,ratios=herb,count=len(herb),outsideTarget=[k for k,v in herb.items()if not .25<=v<=.3]),water=hydro,readback=G,notes=['All new visual GLBs decoded against source corners after barycentric partition and source-material ordering. Physical proxy files also re-read.', 'Only paired same-source shared cuts enter seam maxima. Single-plane touches, hard edges and pre-existing disconnected geometry not treated as cracks. No global manifold or cross-level stitch guarantee.', 'At the archive, snap components within 1e-8 m of the Y=0 clipping plane before computing intersections. Source meshes unchanged.']),
 colliders=r,centreRayFollowup=gaps,materials=dict(sourceImages=M['images'],activeMaterials=len([k for k,v in materials['materials'].items()if v.get('usedBy')]),defaultSlotCarrierAndProxyIDs=M['unassigned'],categories=M['categories'],textureBank=140,B3Textures=len(legacy),B3shared=sum(q['duplicate']for q in legacy.values()),extraTextures=extra,grassMask=M['mask'],terrain=M['ground'],targets=collections.Counter(v['target']for v in materials['materials'].values()if v.get('usedBy'))),
 prototypes=dict(models=len(cat['models']),aliases=len(cat['aliases']),derivedBases=len(aud['bank']['entries']),derivedLOD=sum(n.startswith('HVE1_') for n in cat['aliases']),cAliases=sum(n.startswith('NV2_') for n in cat['aliases']),tuftAliases=sum(n.startswith('Tuft ') for n in cat['aliases']),heldLevelFamilies=sum(f['uniqueLevels']<3 for f in IDs['families'].values())),
 assembly=A,limits=['E3 importer, runtime, real material responses, rain and grass generation pending. No Unity Editor execution or frame-rate test.','Routes are offline surface/contact comparisons at authored samples. Existing misses retained. E4 must test capsule passage and dynamic loading.','Contact checks compare the same selected collider set before and after writing. No new roads or gap pads added.'])
dump(V/'B4_4E2_Export_Audit.json',validate)
def mdtable(items):
 return '\n'.join('| '+str(k)+' | '+str(v)+' |'for k,v in items.items())
z=G['maximum'];stats=validate['B3']['physical']
summary=f"""# 隱村 v78 B4.4E-2 ｜ 離線匯出驗收

資料已在 Unity 專案外從五個 ZIP 組裝並回讀。E1 為世界與碰撞，E2 為原型、實例、材質規格與驗收紀錄。所有原始包的 SHA-256 在完成後均與施工前一致。未回存 Blender，未引入舊放樣表。

## 核對結果

| 項目 | 實測 |
|---|---|
| 物件清冊 | 2,312 個場景物件加 1 個動態雨滴碰撞引用。未分類 0 |
| 原始點 | 482 個宿主、331,777 點 |
| 排除 | 62 個停用宿主共 64,672 點，另列 8 個特效宿主共 9,833 點，另扣已實體化 1 點 |
| 全圖 | 412 個有效宿主、257,271 筆唯一放樣，195 個 128 m 區塊 |
| 樹木和樹冠組件 | {ins['byTable']['Tree']:,} 筆，含獨立枝葉組件，不能解讀為整株樹數 |
| 花草 | {ins['byTable']['Flora']:,} 筆 |
| 建築、岩石與其他細節 | {ins['byTable']['Arch_and_Rock']:,} 筆 |
| 基準矩陣 | 存檔 249,346，茶園 249,555，兩機位雜湊都與 E-1 相符 |
| 世界矩陣回讀 | 全部 257,271 筆轉換後 3×4 矩陣差 0，四元數與縮放重建的最大係數差 {I['rotationScaleMaxCoefficient']:.3g} |
| 選款 | 78,978 筆實測 PickIndex 符合。最大倍率樣本逐角回讀 {I['worldVertexSamples']:,} 次，世界頂點最大誤差 {I['worldVertexErrorM']*1000:.6f} mm |
| 完成組裝 | {done['meshes']:,} 個網格，{done['vertices']:,} 頂點，{done['triangles']:,} 面。含各 LOD、碰撞與原型，不能當作一幀面數 |
| 單一網格 | 最大 {done['maxMeshVertices']:,} 頂點 |
| 共同切縫 | {G['counts']['matched']:,} 組同源切點。位置最大差 {z['seamPositionM']:.3g} m，法線 {z['seamNormal']:.3g}，其餘插值通道 {z['seamOtherAttributes']:.3g} |
| 組裝缺漏 | 模型 0、材質鍵 0、貼圖 0、實例指向 0、非預期舊版回填 0 |

茶園比存檔機位多 209 筆。Ancestral 的 lotus end、rafter、chestnut 各多 63、2、5 筆，Ridge 的 lotus end 多 139 筆。38 個受距離控制的宿主合計多出 7,925 筆，包含 B4 Joints • pegs 的 2,734 筆。相同位置的合法實例保留來源點 ID。車前草的 4,913 個實例和 1,422 面實體路緣各交付一次，原點索引 2237 未重生。

## B3 與模型去向

| 槽位狀態 | 筆數 |
|---|---|
{mdtable(stats)}

483 個槽位逐一核對，264 項 storedIndex 與實際索引不同。81 個面數有變的槽位含 18 份有效模型與 63 個保留空槽。空槽保留歷史身份，主場景依有效映射轉到適配模型。其餘槽位另核對拓撲、法線、UV、顏色、分材質與比例。15 份舊模型在大倍率時的量化誤差超標，已用現行來源取代。四個超大骨架本機拆成 {done['localFrameParts']} 份，逐三角角點的量化資料一致。

44 份適配母型與 88 個中遠景網格、17 款 C 庫模型共 51 個分級名稱和 8 款草叢均已登錄。同內容採用別名，缺少獨立遠景的家族沿用最近可用層。17 組木構已在現行靜態表面，371 筆舊地標索引不再生成。原 140 張共用貼圖與舊庫 34 張比對，7 張同內容。剩餘 27 張中實際需要 {len(extra)} 張，由組裝程式提取。

## 世界與畫面邊界

793 個可見實體網格原共 5,704,179 面。切割保留材質分界與逐角通道。28 份 B42 共 {t0:,} 面，減面後再切塊。切塊後 LOD0 共 {I['layers']['LOD0']:,} 面、LOD1 共 {I['layers']['LOD1']:,} 面。21 個區塊中景比例為 {min(herb.values()):.2%} 至 {max(herb.values()):.2%}。建議由 50 m 開始降階，120 m 剔除。

同級交界按原面對帳。切割前在藏書閣兩份匯出副本把距格線不足 10 奈米的 Y 分量吸附到格線，消除極薄重複端點。整體浮點回讀最大來源差 {z['sourceToFileM']*1000:.6f} mm，與兩側相接的差值分開計算。單側碰線、原有硬邊、不同來源的接觸與不同 LOD 間的實際切換畫面不在同源接縫統計內。E-3 須遵守整組載入與遠近景互斥。材質為重建規格，尚未在 Unity 還原著色。

## 通行例外

以相同碰撞集合的匯出前幾何及檔案回讀幾何比對。44 條路線 28,994 點和 128 個門口 1,152 點的新增接觸、接觸消失、新增踏空均為 0。路線既有包圍盒接觸 {r['routes']['contactAfter']:,} 點，門口 {r['doors']['contactAfter']} 點。接觸可能來自踏面，不直接等同卡住。路線有效踏面高差最大 {r['routes']['maxSupportChangeM']*1000:.6f} mm。

露天劇場石坡與根橋木板使用完整踏面。82 組樹木和根橋代理均登錄，Frame1261 簡化代理預設停用以免與實體踏面重疊。雨滴碰撞僅保留天氣引用。

中心垂直探測在眼點下 0.5 至 3 m 範圍，有 {len(gaps)} 點在匯出前後均未找到可走踏面。另查原始可見面與全圖 LOD0 放樣，結果如下。四周各偏 0.12 m 後只有 11052 仍未命中。保留原貌，未擅自補路或加隱形碰撞。

| 取樣序號 | 路線 | Unity XYZ（m） | 下方最近可見面與高度差 |
|---|---|---|---|
"""
for item in gaps:
 hit=item['surfaces'][0] if item['surfaces'] else None
 line=hit[0]+' '+str(round(hit[1],4))+' m'if hit else '10 m 內無'
 summary+=f"| {item['point']} | {item['route']} | {', '.join(f'{x:.4f}'for x in item['xyz'])} | {line} |\n"
summary+="""
## 使用方式與待驗收

依根目錄 README_E2.md 在 Unity 專案外組裝。程式會核對檔案內容、模型路徑、緩衝區、索引、實例及依賴。完整輸入 SHA-256、逐宿主證據、分區預算及回讀數值見 B4_4E2_Export_Audit.json 和 Chunks_Index.json。

E-3 尚需實作分批匯入、串流、材質與動態系統。E-4 須實測角色膠囊、船屋與岬角踏面、LOD 過渡、跨區地標、記憶體、幀時間和畫面。Unity 實機效能留待 E-4 驗證。
"""
(V/'B4_4E2_Summary.md').write_text(summary,encoding='utf-8')
print('AUDITED',done, len(gaps))
