# 隱村 v78-B4.4E-3D ｜ Unity 樹種熱替換、分區試載與 E-4 自動巡檢

## 施工基準與交付範圍

以 Hidden_Village_v78-B4.4E3C_Unity_Toolkit.zip 的完整程式為基準，使用 Unity 6000.0.62f1、URP 17.0.4、Linear，保留原有資料組裝、診斷切片、動態串流、材質、風場、天氣、遮罩、物理和驗證工具。執行 E-3D 程式建置與離線驗收。E-4 正式測試須在安裝 Unity 的目標電腦執行。

保留以下五個原始 ZIP。按 Tools/Inputs.json 核對大小和 SHA-256。若已有 HV_Assembled 就直接讀取，否則執行 Tools/assemble_and_compile.py 重建於專案外。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

1. Blender 母檔、外庫、五包、原始 JSON、E3_Binary、材質貼圖、模型與碰撞代理全數唯讀。禁止改寫場景放樣、樹種索引、樹冠、地形、水位、路線和門口。本單不執行 B4.4C 或 B4.4D 的任何植物替換。所有新樹預設停用，僅在使用者明確載入設定後暫時改變渲染來源。
2. 保留 195 格、257,271 筆放樣、24,071 個候選批次、45,504 筆實例代理、11 組有效木構、兩片 O1246 根橋橋板。Frame1261 的 O0896 禁用。不得生成 371 株歷史地標樹或回用舊 B3 放樣。
3. 保持現有鏡射、矩陣、成批顏色、LOD 距離及遲滯、硬性 viewLimit、遠景地形保護、地標相依、每批至多 256、背景工作取消與分幀上傳。禁止水面、葉片或新樹另外加入玩家碰撞圈。

## 一、整株樹種熱替換

- 實作 HVTreeSpeciesSwapper.cs 和 Hidden Village → Tree Species Swapper。以 E2/Config/Tree_Species_Swap_Map.json、E3_Binary/Handoff.json、Global_String_and_Family_Table.json 和各格原始記錄交叉驗證。98 槽中只開放 TREE_SLOT 57 個與 CHERRY_TREE 10 個。GIANT_FOLIAGE 15、CROWN_TIP 7、COMPONENT_REVIEW 9 全部鎖定，不得套用整樹。介面需清楚標示原型、角色和保護狀態。
- 使用獨立的 Tree_Species_User_Overrides.json 和使用者自有 GLB，放在專案及五包之外。提供可編輯範本與空設定。編輯器可選槽位、選三層模型、設定 key、weight、heightScale，支援單一替換、保留部分 original 的權重混種、讀取、儲存、驗證、Play Mode 熱重載和一鍵還原。未設定的槽位完全保留。原始 JSON 不參與寫入。
- 新樹採 glTF 2.0 靜態自包含 GLB。處理局部節點變換、左右手座標、三角繞序、法線、UV、頂點色與常用基色及透明裁切。清楚列出支援範圍和限制。越界相對路徑、缺層、零高度、非有限數、錯誤權重、重複 key、檔案損壞、不支援的模型及超出預算均應明確拒絕，不能破壞目前可用版本。
- 僅對外部新樹，逐層測量轉換到 Unity 局部空間並包含所有可見節點的實際包圍盒。以底部和高度為基準。s = slot.heightM / newHeight × heightScale，ty = slot.baseY − newBaseY × s，渲染矩陣為 M × Translate(0, ty, 0) × Scale(s)。選項倍率優先，缺省繼承使用者槽位、再繼承來源槽位。原始模型不套補償。禁止將倍率重複用在平移、重置水平原點、覆寫 M 或以新模型的碰撞取代既有代理。
- 依槽位 seed、實際 host ID 和 sourcePoint 計算跨平台固定雜湊，不能以列序、機位、格號或 LOD 當亂數。變體選擇要跨格重載和 LOD 穩定。依選出的變體與實際 LOD 重新分批，顏色和矩陣同序。需考慮更寬、更高的新樹包圍盒，避免舊批次界線造成錯剔除。
- 先在背景解析全部新設定，再分批於 Unity 主執行緒建立資源。所有層均就緒才提交。若失敗、取消或過期，保留舊設定並釋放暫存。停止串流時清理變體。原模型保留供還原。診斷單模型及舊版小切片保持原始來源以供對照。

## 二、Editor 分階段載入

- 提供 Hidden Village 統一操作入口，串接現有 Control Panel、World Streaming、Weather and Materials、Tree Species Swapper 和巡檢面板。先預檢 Verification.json、E3_Binary、各格與資產，再選試點。開專案不能自動載入全圖。
- 保留 E-3A 六個小切片。新增三組有限範圍串流試點，按格心 3×3 或具名目標格群限制地形、實例、草及玩家物理。顯式收進完整地標與必要水系相依，避免切半或額外載入全圖。A 組為跨谷水橋與水運儀象台，B 組為村落與茶籬，C 組為東北遺跡、巨木和根橋。相距遠的子區應列為可獨立到達的機位。
- 全村模式保留自由飛行、地面膠囊、動態碰撞、44 條路線起點與六機位。路線是已含視點高度的 Unity 世界座標，禁止再加眼高或鏡射。切換試點、全村或停止時取消舊載入，避免兩份場景重疊。

## 三、E-4 自動巡檢與遙測

1. 實作 HVRuntimeTelemetryExporter.cs 與一鍵巡檢。提供快速驗證、完整巡航、取消與明確報告位置。只有啟動全村後才允許巡檢。先等周邊物理、視覺及相依資料穩定，再暖機與定點取樣。移動期間和穩定取樣分開計算。保留逾時、載入失敗與取消狀態。失敗不可當通過，缺計數器輸出 null。
2. 讀 Dynamic_FX_Emitters.json 的 routesUnity 及 E4_Regression_Probes.json，依既有順序以雙精度三維弧長等分，每段取樣間隔至多 0.18 m，44 條 22,878 控制點重建 28,994 個樣本。使用零起始索引。另測 128 個門口共 1,152 個樣本。不得將路線間傳送算成一條連續步行段。
3. 六個水岸點須單獨取樣。v38-lantern-cape 為 5197、5240，v39-south-boathouse 為 11052、11053、11169、11195。對照來源路線、位置及基準支撐。保留 11052 原有缺踏面項，不補路或強制吸地。
4. 只查已就緒的玩家碰撞層，分開記錄中心支撐、四個水平 ±0.12 m 偏移、法線、半徑 0.36 m 與總高 1.885 m 的膠囊淨空以及相鄰取樣間掃掠。E2 的支撐範圍是眼下 0.5 至 3 m，法線垂直分量絕對值至少 0.3。記明 Unity 物理查詢、歷史離線盒形測試及實際角色行走之差別。未載入和碰撞缺失要分開。
5. 每個定點與巡航分區記錄 FPS、幀時間平均和尾端分位、可用 Draw Calls、程式提交的實例批次、託管及原生記憶體統計、快取、錯誤、等候模型與逾時。清楚標出計數來源、估算值和不可用欄。報告需含平台、Unity 版本、裝置、解析度、運行模式、設定摘要、外部替換及資料版本，禁止以提交次數冒充 GPU 實測。
6. 本機執行後寫出 B4_4E4_Unity_Live_Report.json。保留每次執行結果與可追查異常。測量期間避免同步寫檔造成干擾，退出時恢復相機控制，停止工作時可保留部分結果。不交付虛構的實機報告。

## 四、離線驗收及交付

- 使用真實五包重跑組裝與回讀，驗 195 格、完整矩陣、模型、材質、貼圖、試點、物理、草地及風場。檢查全槽保護與全場選種重現性。使用臨時合成 GLB 測試非零樹根、不同 LOD、權重、原樹還原、越界和錯檔，不交付或套用測試樹。
- 回讀全部路線、歷史點、門口及試點的載入範圍和地標相依。實際編譯純 C# 程式，盡量執行 Runtime 與 Editor 型別檢查。重驗 E-3C Shader 檔案，清楚區分離線回讀、替代宣告編譯與 Unity 6 實機。未進 Unity 不宣稱 FPS、通行、SRP Batcher 或畫面通過。
- 交付 Hidden_Village_v78-B4.4E3D_Unity_Toolkit.zip，單包小於 50,000,000 bytes，包含完整 Unity 專案、前序工具、範本、程式、離線重驗、Validation/B4_4E3D_Audit.json、Validation/B4_4E3D_Summary.md 及 README_E3_to_E4.md。另交付本提示詞與摘要。保留歷史 E-3A 至 E-3C 證據，清楚標註來源。禁止重包原始五包、整村放樣、使用者模型或貼圖。
