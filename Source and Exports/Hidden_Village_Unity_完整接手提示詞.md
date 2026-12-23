# Hidden Village ｜ Unity 原專案還原提示詞

你是這個 RPG 的 Unity 開發者。請直接動手修改現有專案，以使用者提供的 Blender 母檔為畫面依據，在同一個可玩的村莊裡還原整體場景。先解決出生大橋和寧靜湖的水面，再逐區處理全村。不要另建專案、展示關卡、替代村莊或獨立播放器。不要打包。不要把備份、改圖、匯入清單或 CLI 成功當成完成交付。

## 工作位置與來源

工作區為 `C:\Users\TUF\Documents\Codex\2026-12-12\new-chat`。以 `outputs/UnityMCP` 為唯一遊戲專案。使用 Unity CLI 連接正在開啟這個路徑的編輯器，先核對目前的版本、PID、場景、Play 模式及未存變更。專案記錄版本為 Unity 6000.6.12f1，渲染管線為 URP。沿用 `Assets/Scenes/TitleScreen.unity` 與 `Assets/Scenes/SampleScene.unity`、現有程式、資源和操作流程。不要更新 CLI 或改動其他專案。若玩家正在操作，不可搶鏡頭、停掉其遊戲或覆寫真實存檔。

只認 `SourceAssets/HiddenVillage/Manifest.json` 對應的下列七包。保留原 ZIP、相依路徑與雜湊。不要把 E4 驗證包算進去。各包依用途整合，避免同一棵樹、同一座橋或同一片水被載入兩次。

1. `Hidden_Village_v78-B4.4A_Shared_Libs.zip` 提供共用建築、地形、樹木、天氣碰撞、模型及貼圖。
2. `Hidden_Village_v78-B4.4B_Nature_Lib_C.zip` 提供植物、貼圖與 LOD 資源。
3. `Hidden_Village_v78-B3_Unity_Nature_Assets.zip` 提供 Unity 樹石原型及相依資料。
4. `Hidden_Village_v78-B4.4E2_Unity_E1_World.zip` 提供世界地形、建築、水域、地標與碰撞。
5. `Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip` 提供模型原型、全村放樣、材質還原規格與串流資料。
6. `Hidden_Village_v78-B4.4E3D_Unity_Toolkit.zip` 提供組裝與載入工具。沿用現有整合，不要用範本蓋掉遊戲。
7. `Hidden_Village_v78-B4.4E1_Scene_Light.zip` 內含 Blender 母檔和衍生 LOD。務必原封保留。與 1、2 的連結庫一起開啟，作為原本造型、位置、比例、材質、天空、燈光與水體動態的對照。

## 已知狀態與優先原則

專案內 `HV_Assembled` 已有本地場景資料。確認遊戲實際使用這個目錄，留意環境變數及編輯器偏好覆寫。清單記錄 195 區、4,179 個網格、898 個原型、257,271 筆實例、144 個貼圖檔。這些是資料量，不能拿來證明實際畫面正確。既有組裝有四個原型拆件，核對 `Resolved_Models.json` 後再判斷有無缺件。勿強迫所有 LOD、碰撞代理、重複貼圖或隱藏模型同時繪製。

母檔可從工作區 `outputs/checks/BlenderLook/original/Hidden_Village_Scene_Light.blend` 讀取。該目錄的上層有 `blender.json`、原版 A-01 至 A-07、Before 截圖及 BeforeSrc 舊檔。不可直接回蓋整份舊檔。先前已改過場景路徑、天空、太陽、樹木、地形邊界、草密度和靜態載入距離。請從文末的最近一次實測記錄接手。優先找出差異根因，不要用新的自訂風格代替使用者原版。

## 第一項　出生大橋與寧靜湖

1. 新遊戲出生在大橋面上，起點約為 Unity X -418.2、Y 0.24、Z 620，朝向 194.84 度。從橋面兩側、斜俯視、湖岸貼地、水面高度、水下、河口和上下游看同一片水。用母檔的 lake-10-island、lake-11-shore、b3-06-lakeshore-willows-reeds、b2-09-lake-estuary 及對應第三人稱視點比較，匹配鏡頭和視角。Blender 座標轉 Unity 為 (-X,Z,-Y)，已轉為 Unity 的資料不可再轉一次。
2. 找到原版寧靜湖 O1884、河口 O0946、岸緣 O1340、村落建築 O1939、湖邊水階 O1859。檢查湖面高度、河床、岸線、橋底、遮罩、物件原點、法線、反射卡、泡沫、重複平面、LOD 以及地面載入順序。分辨真浮空、缺岸、穿地、倒影錯位與遠處懸空水道。只修實際成因。不要全圖強壓單一高度，也不要刪掉原有瀑布和有支撐的架空水道。
3. 讀取母檔 `B2 · lake` 的實際節點、UV、貼圖、光學參數和動畫。對照 `HV_Assembled/E2/Materials/Material_Rebuild_Spec.json` 內的 `A|Image_21`、`AW4_Optics_lake`、`AW4_Waves_Lake`、`B24_Dream_lake`。按實際連線將原始資料帶進 Unity。還原深淺水色、透光、水底、岸邊過渡、平靜湖面細波及天空和建築倒影。流水按流向，落差才有水花。消除人工色塊、硬矩形接縫、漂浮水片、整片白泡和塑膠感。不要把 Blender 靜態截圖貼成湖面。
4. 沿用 `Assets/HiddenVillage/Runtime` 的 HVSurfaceBinder、HVSurfaceIndex、HVWorldStreamer、HVStreamPlan、HVAssetCache、HVGltfLoader、HVWaterVolume，以及 `Shaders/HVSurfaceCommon.hlsl`、HV_WaterSuite 等現有實作。檢查水體表面與 `Resources/HVWater.bytes`、`Assets/GameScreen/AdventurePlayer.Swim.cs` 取樣是否一致。若需重建深度，先查工作區 `outputs/checks/LakeDive/Bathymetry.cs` 的實際來源路徑。避免碰撞或水深資料和渲染分家。
5. 跳下大橋應自然入水、游泳、下潛、上浮及走回岸上。不可傳送回陸地或踩在水面。檢查岸邊與水下的鏡頭轉換、動態漣漪和高速移動。水體未解決前先別轉去美化別處。

## 第二項　全村畫面、碰撞與載入

逐區核對水域、地形、植被、村屋、道路、橋、峽谷、水車、水道、神殿、森林、茶園、草地、花、遠山、材質、光影與天氣。使用母檔提供的顏色、貼圖投影、頂點色、實例變換、LOD 和風動，避免黑樹、白樹幹、裸露三角形、遠景破洞及空中建物。用原生即時材質重建不支援的 Blender 節點，清楚說明殘留差異。保留原本完整地圖的可達性。不要用縮小地圖或遮霧掩飾缺件。

全圖檢查碰撞、進得去出不來的樹木與物件、地面缺口、穿模、橋面和岸邊接縫、快速移動時的地形串流、角色轉彎、鏡頭遮擋、讀檔位置和出生點。角色沿用既有 10 倍移速。先讓出生與附近區域可玩，再載入遠景。量測首次可操作時間、後續載入、記憶體和錯誤，特別注意目前的 3000 公尺載入半徑。只在有證據時調整。

## 必須保留的遊戲內容

- 遊戲介面和台詞全英文。保留原本片頭靜音循環背景、循環 BGM「風過水倫」、草地上的白色呼吸文字 Click to Enter、按鍵音效與動態回饋。
- 正式新遊戲才播打雷片段，Esc 提示穩定兩秒再淡出，跳過須確認。片尾黑屏一秒再進開頭對話。Continue 和讀檔直接回到進度。開發測試用隔離存檔跳過動畫，不改正式規則。
- 保留 Aaron Walter、乃蛙、振翅動畫與同步音效、角色移動音效。W 移動，W 加滑鼠右鍵快跑，Space 跳躍，P 切換乃蛙及跟隨鏡頭。操控乃蛙時主角停下。保留既有升降、游泳與潛水鍵。F 統一互動，勿恢復 T 對話。
- 保留左上地圖 M、右側齒輪及下方 F1、右上 Tab 與背包 B、設定、音量、靈敏度、全部按鍵教學，以及開場後的基礎操作與召喚撿取教學。勿加回被取消的立牌或對話。
- 對話沿用當時場景，隱藏中央角色。主角右側、其他人左側半身立繪，說話者較亮，乃蛙使用完全體及表情版本。保留逐字顯示、空白鍵補完或下一句、Esc 確認跳過。
- 保護自動存檔和三個手動欄位。不改玩家資料來通過測試，不把測試位置寫入進度。卡住的舊檔用副本重現。不要為了還原場景而重置遊戲。

## 工作與交付

按專案指示工作。所有改動都直接落在這個原專案。先檢查已有實作，保留使用者其他變更。對重要修改留可重跑檢查。每次修改後從 Unity CLI 確認編譯、Console、著色器、實際場景和遊戲鏡頭。用同角度原檔和實機畫面比對，優先給出出生大橋及湖邊的可核對成果。測試結束只關閉自己啟動的測試，恢復原本狀態。

用繁體中文簡短回報已修改、已實測、尚未解決的內容及檔案位置。不要要求使用者重複列七包，不要重問已經決定的事項。素材齊全、編譯成功、實際顯示和玩法通過是不同結果。未看過或未驗證的部分如實寫明。不要宣稱已百分之百還原。

## 2026-12-18 實測記錄

後續先查工作區 `outputs/checks/BlenderLook`。以下數字來自當次隔離存檔測試，後續變更須重測。不要覆寫既有取樣記錄。

- 已由原專案 `SampleScene` 讀取 `UnityMCP/HV_Assembled`。七包雜湊、Blender 母檔、模型、材質路由和水深資料通過檢查。遊戲從母檔渲染的天空全景讀取遠山。湖面已接入 Image_21、即時平面倒影、水紋及漣漪。水面覆蓋格須先有地形，湖區出生時等 11 個區塊的岸線及建築載入。
- 先前 1,536 MiB 資源快取在跨區測試觸頂。現有場景已改為 2,048 MiB。最後一輪 15 個視角均載入完成，沒有缺件計數或載入失敗，取樣時最高快取估計 1,904 MiB。Unity 編輯器此次進入 SampleScene 到出生區可用約 18.76 秒，附近載入全部穩定約 42.21 秒。這兩個數字未計片頭，後續仍可改善。
- 對照 `OriginalBridge.png` 與 `UnityBridge.png`、`OriginalShore.png` 與 `UnityShore.png`、`OriginalIsland.png` 與 `UnityIsland.png`。檢查動態可看 `UnityShoreMotion.png`。地圖和視角記錄在 `Grid.txt`、`Complete.txt`、`Unity.txt`。輸入測試記錄在 `SwimAgain.txt`。用 `python -X utf8 outputs/checks/BlenderLook/test_village.py` 可重查資源與這批記錄。該腳本不會自行啟動新一輪 Unity 操作。
- 195 區抽測 39,207 次移動，未出現測試定義的掉落或卡死。30,146 個路徑及門口樣點中有 101 個靜態射線或斜面提示，角色實走 44 條路線和 128 個門口，雙向合計 59,948 次移動均通過。從大橋跳入湖內、下潛至 4.19 公尺、上浮及走回岸上均有紀錄。測試結束時已回到原本的 TitleScreen。
- URP 以即時運算重建 Blender 節點效果。橋欄、林下陰影及岸石的明暗、部分遠景植被密度仍有差異。已抽查的橋面與湖岸沒有再看到整片水懸空，不能據此保證每個岸邊角度均無問題。保留現有資料及測試依據，優先處理使用者回報的具體地點。
