# 隱村 v78 B4.4E-2 ｜ Unity 資料交接

這是 E-2 離線資料。Unity 實機效能留待 E-4 驗證。全量資料請留在 Unity 專案外，等 E-3 的匯入器做分批載入。請勿把整個資料夾直接拖入 Assets。

## 本機組裝

將下列五個原始 ZIP 放進同一資料夾。保留檔名，無須整包解壓。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

從最後一包只取出根目錄的 assemble_unity_bundle.py、verify_unity_bundle.py、Dependency_Manifest.json 放到上述資料夾。在該資料夾開啟 PowerShell，使用 Python 3.10 以上與 NumPy。另預留約 2 GB 以上可用空間。

```powershell
py -3 -m pip install numpy
py -3 assemble_unity_bundle.py
```

macOS 或 Linux 使用 python3 代替 py -3。成功時 HV_Assembled 下會有 Verification.json 與 Resolved_Models.json。若已有同名目錄，用 --out 指定尚未使用的名稱。重驗時執行下列指令。

```powershell
py -3 verify_unity_bundle.py HV_Assembled
```

組裝程式先校驗原 B、C、B3 的整包 SHA-256，再逐檔核對兩個新包內的資料。驗收報告和說明文件不屬於執行資料。衝突、缺檔或資料雜湊錯誤會停止。不要以舊版實例補檔。B3 模型與增量貼圖依實際引用選取，不會匯入舊放樣。四個大型骨架在本機依三角面拆分，逐角比較原始量化通道後，組裝目錄只留拆分版本，來源 ZIP 不變。

## E-3 接線要點

- 以 E2/Streaming/Chunks_Index.json 作為入口，從 E1/Surface_Index.json 取得來源與材質。每個 GLB 的 node.translation 已含格心，使用一次。區塊索引沿 Blender XY 取 floor，等於 Unity 的 floor(−X/128)、floor(−Z/128)。負值不能直接截斷。包圍盒含模型可能伸入的鄰區。
- glTF 檔為右手 Y-up，載入 Unity 時讓匯入器鏡射一次 X、調整繞序和切線手性。JSON 變換已是 Unity 座標。WorldMatrices.f32 為小端 row-major 3×4，每筆 48 bytes，matrixRow 從 0 計。使用原始矩陣可避免重建四元數造成的浮點差。每筆識別碼為 host 及 sourcePoint，切換 LOD 不重生。額外欄位由 E2/Config/Instance_Families.json 各 host 的 extraColumns 解讀。
- 以 Resolved_Models.json 解出實際路徑，禁止掃描資料夾後自動把所有模型建到場上。空槽只依新版 redirect。接線以 pickIndex 為準。Tree_Species_Swap_Map.json 的 models 為預設邏輯鍵，將來在 E-3 解析自訂 choices 和等高係數。原始枝葉、樹幹與組件的放樣身份須分開。
- Landmark_Dependencies.json 定義跨區整組切換。載齊近景後再關閉相應遠景，共用檔案只畫一次。Horizon_Shell 依整組切換，連續水面常駐。17 組木骨架已分配給現行靜態表面。禁止把 371 筆舊地標樹索引再次放樣。水系中混合岸岩、田埂與槽體依材質槽分開處理。
- E1/Colliders/Registry.json 為碰撞依據。不要將整片可視網格、樹葉、草花、遠景或雨碰撞做成實體阻擋。根橋 Frame1261 預設使用木板原踏面，簡化代理保留但停用。碰撞與可視剔除需分開管理。讀取主表的每筆矩陣可放置對應樹幹或建築碰撞。
- Grass_System_Data.json 有兩組各四款草叢。Meadow 是程序散佈載體，與 CampusGround 共用表面時不重畫地面。Dynamic_FX_Emitters.json 存放八組發射器、相機、燈光、路線與門口。降雨碰撞保留 B 庫引用，不是這一階段的可執行粒子系統。
- E2/Materials/Material_Rebuild_Spec.json 以 GLB 的 rebuildKey 或舊模型的 drawMaterials 對應材質。保留 _AW4_COVER、_AW4_SUNBLOCK、線性色及資料 UV。資料 UV 不翻 V，也不可重用於光照貼圖。標準 glTF 預覽不含 Blender 完整節點效果。透明裁切預設值需在 E-3 對照原圖調整。
- 本次資料仍是完整 JSON 表。E-3 應先轉為逐區可定位的資料或逐段解析，避免一次建出全部 GameObject。先驗證跨谷水橋、村落核心與東北森林，再做全村分批匯入。

## 重建匯出資料

單純使用資料不需 Blender。要重新生成時，使用乾淨工作目錄，將 E1 的 scripts/ 及 E2 的根目錄兩支 Python 和本說明放在 out/。在 Review/ 放入上述前三個原始資產包、Hidden_Village_v78-B4.4E1_Scene_Light.zip 和 Hidden_Village_v78-B4.4B_Scene_Light.zip。歷史包只用於來源鑑定。準備 Blender 4.3.2、Linux Bash、g++、Python 3.12、NumPy、SciPy 及 Pillow。執行 bash out/scripts/rebuild.sh。保留至少 12 GB 暫存空間。Blender 版本與網格簡化演算法可能影響位元級重現，應以來源雜湊、逐宿主計數與幾何回讀驗收。此管線不寫回任何 .blend。
