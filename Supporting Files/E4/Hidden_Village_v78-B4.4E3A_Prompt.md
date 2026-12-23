# 隱村 v78-B4.4E-3A ｜ Unity 6 URP 專案骨架、唯讀組裝、區塊二進位編譯及小區域載入驗證

## 任務與範圍

請編寫並執行 E-3A，以 E-2 已驗證的資料為基礎，建立可透過 Unity Hub 加入的 Unity 6.0 LTS、URP 17 專案、離線工具及首個小規模試載。交付完整原始碼、中文操作手冊、實測報告與可重跑命令。使用者不應手動設定上千筆材質、放樣或逐個匯入 GLB。

E-2 通過的是檔案組裝及離線回讀。本階段必須區分離線、Unity Editor、實機三種證據。能使用正版 Unity 時請實際編譯及試載。若沒有可用 Editor，應盡量讓正式 C# 解析核心在 Unity 外執行，對 Unity 專屬部分做可行的編譯或靜態檢查，報告明列未驗證項。不得將替身 API、文字檢查或 Python 讀檔當作 Editor 通過。

## 一、唯讀來源與一鍵組裝

同一資料夾需有以下五個原始 ZIP，保留原檔名與內容。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

舊 A、B、C、B3、E1、E2 與 Blender 母檔全部凍結。禁止變動位置、物種、原有幾何、樹冠、碰撞、道路、地形、水體及既有貼圖。不得重包資產或使用歷史 203,582 筆放樣。A 包無須參與 Unity 資料組裝。

1. Tools/assemble_and_compile.py 使用 Python 3.10+ 標準庫和 NumPy，在 Windows 及 Linux 可執行。固定五包整檔 SHA-256，執行前校驗，從合格的 E2 ZIP 取出原組裝器、驗證器和清單到臨時目錄，建立 HV_Assembled。對同版已組裝資料支援重驗。缺件、錯版、損壞、未知路徑應明確失敗，保留舊成果，禁止偷偷以空檔或舊模型回填。
2. HV_Assembled 及其 E3_Binary 子目錄放在專案外。不可放入 Unity 的 Assets、Resources、Packages。使用相鄰目錄、環境變數或 Editor 記住的路徑。所有路徑可搬移。
3. 讀取 Verification.json、Resolved_Models.json、E1/Surface_Index.json、E1/Colliders/Registry.json、Landmark_Dependencies.json、E2/Config、E2/Streaming 與 Material_Rebuild_Spec.json 等真實結構。四個舊骨架分為 11 份，解析時以組裝後清單為準。完整回讀 4,179 個網格、898 個模型 ID、144 個實際貼圖檔。每個網格小於 65,000 頂點。模型、貼圖、材質鍵及放樣引用缺漏必須為 0。

## 二、離線編譯與獨立回讀

1. Tools/compile_streaming_chunks.py 建立 E3_Binary/Global_String_and_Family_Table.json、Cells/<cx>_<cz>.hvcell、檔案雜湊清單及格式說明。依完整 Chunks_Index 產生 195 格，190 格含實例、5 格純靜態，空格亦要有合法檔頭。格線為 floor(-UnityX/128)、floor(-UnityZ/128)，含負座標與邊界測試。
2. 三張放樣表應有 Tree 59,877、Flora 133,702、Arch_and_Rock 63,692，總計 257,271。唯一鍵使用 hostId 和 sourcePoint，保留 matrixRow、family、物種、碰撞指向、viewLimit、breaks、三階 LOD、全部 extraColumns 與其型別。保留可追溯的來源 TRS。雜湊只作確定性種子。保留原位置重合的不同元件與空槽轉接。B3 以 pickIndex 及現行 resolved 映射為準。
3. 直接複製 WorldMatrices.f32 每筆 48 bytes 小端序、3×4 row-major 的 Unity 世界矩陣。不得再次鏡射，也不得用四元數重建作為權威值。依 host 的欄位順序讀取 instance_tint、B41_pigment，不裁切大於 1 的值，無色預設白。保留原始額外資料及未來用途。
4. 每格依 family、行列式符號及空間子格預分組，每批最多 511 筆。批次為候選集合，E-3B 再按距離、LOD、子網格、材質及替換選擇發出真正繪製。boundsB 先轉 Unity 局部座標，聯集全三層包圍盒後以矩陣轉世界，外擴至包含所有實例。現有負行列式應為 0，另產生合成鏡像測試。極小正行列式不可刪除。
5. 格式需有 magic、版本、座標、計數、區段表、對齊、完整性檢查及明確上限。由獨立回讀程序按 matrixRow 還原來源順序，驗證所有矩陣位元完全相同、顏色、ID、批次、格線、屬性、碰撞、包圍盒及純靜態格。另測試缺檔、錯版、截斷或內容損壞，驗證拒絕錯誤輸入。

## 三、唯一顯示權與跨階段契約

- 建立 Render_Ownership_Manifest.json。普通區塊清單與地標表重疊的 1,306 個 URI 只指定一個顯示管理者，33 個遠近共用構件保留單一身份。逐一區分地形、地標、連續水體、B42 草本、普通靜態、程序載體、碰撞及只供實例的原型。引用計數與是否顯示必須分離。
- Horizon_Shell 遍佈 195 格，禁止依整體包圍盒啟用全部近景。記錄遠景基底與逐區近景策略、相鄰不同階接縫待驗項。大型地標保留整組依賴，水系依連續群組。17 個木構來源不再次放樣，371 筆舊地標樹僅供歷史查核。
- 保留 17 份 SystemCarrier 給草地及特效取樣，不重畫。CampusGround、B41 草坪回填保留原可視面。八組 9,833 個發射點的 positionsUnity 與 pointsLocalBlender 參數分開讀。雨滴碰撞只有 B 庫 Blender 引用，明列缺少專用 Unity 幾何，不阻擋玩家。82 組代理均保留，Frame1261 不得同時啟用簡化代理與現行板面。
- 為後續實作保留三種以上不同的物種或組件語意。整株、樹冠、枝端、巨木葉團、木構分開。將來使用獨立 Tree_Species_User_Overrides.json，不能寫回 E2。整株補償為 s = slot.heightM / newHeight × heightScale，偏移 = slot.baseY − newBaseY × s，矩陣順序 M × T × S。先採選項值，缺少時繼承槽位值。

## 四、Unity 6.0 URP 與正式 C# 載入器

1. 專案 HiddenVillage_Unity6_URP/ 應有 ProjectSettings、Packages/manifest.json、Assets/HiddenVillage/Runtime、Editor、Settings、Scenes。固定可重現版本，Linear、URP、SRP Batcher、深度與不透明紋理，陰影起始 150m 四段，預留地形、建築、樹幹、雨滴層。可由首次 Editor 啟動安全建立管線、Renderer、測試場景及預覽材質。使用可解析動態字典的 JSON 套件。不得依賴付費匯入器。
2. 自行實作本資料規格的 HVGltfLoader、HVCellReader 及 HVAssetCache。支援 GLB、外部 glTF + bin、量化、有號與無號正規化、stride、offset、多 primitive、多分片、材質槽、16/32 位索引、節點位移。拒絕越界、非有限數值或不支援格式。背景執行檔案解析，Unity 物件建立與釋放留在主執行緒。提供共享引用計數、延遲回收、取消、容量與錯誤記錄。
3. glTF 向 Unity 只鏡射 X 一次，調整繞序、法線、切線手性。靜態 node.translation 已含格心，禁止再加 origin。保留 COLOR_0 線性色及 _AW4_COVER、_AW4_SUNBLOCK，AW4 放到未佔用的 UV5。缺失通道需可辨識。一般影像 UV0 翻 V，風場與資料 UV 不翻。產出 Vertex_Channel_Manifest.json，依真實圖層識別 Village flow metres，O1976 與 O2287 位於 UV1，禁止作為風力資料。保留原模型分片的局部定位。
4. 材質契約以實際讀取為準。區分 1,300 筆規格、712 筆有 usedBy、166 影像引用及 144 個實體貼圖。逐筆核對材質與貼圖雜湊。保留相同圖檔不同色域的差別、原生著色參數、多水體角色與植物家族語意。88 份 Derived 中遠景不能單靠 PBR 或頂點色分類決定風場。產生來源盤點與待還原狀態，不能偽報正式材質已完成。
5. 提供 Hidden Village 選單，包含選擇路徑、預檢、單一安全小樣區、單模型或單格檢查、卸載、日誌與重驗功能。禁止一開專案即全村載入。預覽只提供比例、基礎色、位置與解析檢查。另提供水橋、村落／茶園、東北遺跡、根橋、靜湖／船屋五處獨立定位，不把遠隔地標誤當同一 3×3。
6. 保留 E-4 探針。原始 44 線共 22,878 控制點，依 E2 累積三維長度每 0.18m 上限重新取樣成 28,994 點。用來源順序和雙精度插值。輸出 5197、5240、11052、11053、11169、11195 的全域索引、路線、精確 Unity 座標、既有結果與門口資料。11052 原有周圍仍無踏面，禁止補路。

## 五、驗收與交付

交付 Hidden_Village_v78-B4.4E3A_Unity_Toolkit.zip，嚴格小於 50,000,000 bytes。包含工具、原始碼、提示詞、中文 README、Validation/B4_4E3A_Binary_Compile_Audit.json、資料契約回讀、C# 測試與限制。大型外部資料、編譯後區塊和原始 ZIP 不隨工具包重複交付。以同資料夾五個 ZIP 在本機一鍵生成並重驗。

E-3B 留下動態串流、LOD、繪製、碰撞與預算控制。E-3C 留下正式 Shader、風草、水體、天氣及畫面比對。E-3D 留下樹種熱換面板和完整巡檢。E-4 實測 Unity 角色、效能、顯示記憶體及六處歷史探針。不得宣稱離線成功等於 Unity 實機已驗收。
