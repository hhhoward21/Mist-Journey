# 隱村 v78-B4.4E-3C ｜ Unity 6 URP 材質、風場、水系、草地與動態天氣

## 目標與保護範圍

請以已完成離線驗證的 Hidden_Village_v78-B4.4E3B_Unity_Toolkit.zip 為唯一程式基準，延續 Unity 6000.0.62f1、URP 17.0.4 和 Linear 工作流程。交付可獨立解壓的 E-3C 完整工具包、中文手冊、原始碼、可重跑檢查和完整材質清冊。實作須接入既有小樣區及全村串流，不能只提供獨立 Shader 檔案。

原始五包維持唯讀，按 Tools/Inputs.json 的 SHA-256 核對。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

1. 沿用 E-3A 和 E-3B 的 HV_Assembled、E3_Binary 及組裝器。不得改寫 Blender 母檔、外庫、原始 GLB、貼圖、放樣矩陣、模型索引、路線、門口、地形、水面高度及碰撞體。不執行 B4.4C、B4.4D 的模型替換。僅在執行期恢復原本的程序草地、頂點動畫與視覺特效，不能新增永久場景放樣。
2. 保留 195 格、257,271 筆放樣、24,071 個候選批次、45,504 筆實例代理、11 組有效木構與根橋精確橋板。Frame1261 的 O0896 禁用。保留地標依賴、地形保守模式、每批 256 上限、視錐、硬性 viewLimit、取消、快取與分幀預算。雨、草和水面永遠不加入玩家物理圈。
3. 資料夾留在 Unity 專案外。工具包可攜帶小型查表資料，不能重包五包、外部貼圖、模型或全村實例。開啟專案不自動載入全村。實作錯誤須可見、可停用，避免回寫素材或以白圖掩蓋缺件。

## 一、材質路由與完整清冊

- 讀取 E2/Materials/Material_Rebuild_Spec.json、E3_Binary/Vertex_Channel_Manifest.json、Render_Ownership_Manifest.json、Global_String_and_Family_Table.json、Material_Inventory.json、Grass_System_Data.json 和 Dynamic_FX_Emitters.json。以實際鍵集合為準。目前是 1,300 筆規格、712 筆有 usedBy、166 筆影像引用及 144 個實體圖檔。舊稿的 1,191 及 140 不作硬編碼。
- 逐一核對全部 4,179 個網格的 primitive 與有效材質鍵。以來源模型、宿主角色、材質鍵、網格通道及是否實例化共同決定變體。由真實 graph.links、Principled 輸入、色域及圖片用途決定底色、Alpha、粗糙度與高度等通道。錯誤色域、不同水體、不同尺度與不同原點不得共用錯誤參數。貼圖以內容雜湊加色域共用，保留引用計數與延遲釋放。
- 不能將 VEGETATION_ALPHA_WIND 名下的雨絲、水花、倒影或建築直接當植物。88 個 Derived 中遠景和 B42 葉料需看模型及子材質。木石、樹皮、葉片、草叢和水體分路，不能按單一父物件名稱決定整件模型。
- 輸出 Validation/B4_4E3C_Material_Restoration_Report.json 和 .md，清楚區分 DIRECT、REBUILT、APPROXIMATED、PENDING、NO_RENDER 與 UNUSED。逐筆說明來源、實際用途、綁定與未重現部分。以可見 primitive 的 PENDING 為驗收項，不能拿未使用或隱藏材質稀釋缺漏。只代表程式映射，Unity 畫面驗收另列。

## 二、URP 共用光照和材質

- 實作 HV_TriplanarLit.shader、HV_FoliageWind.shader、HV_MeadowGrass.shader、HV_WaterSuite.shader，並為雨滴與水花建立獨立輕量 Shader。使用 URP 共用 HLSL，支援 Forward、Forward+ 的主光照路徑、環境光、霧、即時陰影和必要深度通道。保持相同 UnityPerMaterial 配置，GPU 實例屬性置於專用 instancing buffer。保留診斷模式，以便和 E-3B 比較。
- 保留 glTF 至 Unity 單次 X 鏡射、繞序、節點位移、COLOR_0 線性色、一般影像 UV0 翻 V、資料 UV1 至 UV4 不翻、UV5.xy 遮雨與遮日。不得再次加格心或轉換矩陣。實例色 _HV_InstanceTintArray 與矩陣順序相同，不截斷高於 1 的值。實例批次與 Shader 容量一致。遮影、深度、主畫面必須共用頂點動畫及裁切。
- BOX_TRIPLANAR 支援世界或物件空間分軸取樣、法線權重、實際縮放及高低頻細節。PBR、頂點色、純色和地表貼圖分開處理。露天材質依 _HV_GlobalWetness 吸水變暗、增加平滑度，AW4_cover 遮蔽區維持相對乾燥，AW4_sunblock 抑制直射。缺少資料須記錄，不能把未知遮雨當作實測屋頂。
- 葉片雙面，背面法線翻轉、逆光透光、Alpha Clip、可選 Alpha-to-Coverage。讀取 UV1 相位與強度、UV2 柔韌度、UV3.x 根鎖、UV4 濕潤資料。強制錨點位移為零。缺少風場通道時，以整個原型的局部最低點及高度求權重，防止非零或負原點造成漂浮。靜態混合網格無逐株遮罩時優先保持固定。UV1 流向不能誤用作風場。保守擴大動態包圍盒，避免裁切邊緣跳動。

## 三、八種水體與泡沫

- 以宿主、子材質及實際流向層選 profile。湖、河、鈣華池、靛藍母潭、跨谷水橋明渠、水運儀象台、細溪池潭、瀑布分別設定吸收、深淺色、流速、波紋及泡沫。實際為七組常駐水系，indigo 是 travertine 裡的獨立材質。保留水車 Paddle spill 四個普通靜態來源的流動表現。水系內的石材不能誤設為透明水。
- 使用 URP 深度與不透明場景貼圖，計算水深吸收、岸邊白沫、Fresnel、天空反射、雙層波紋、瀑布條紋、雨紋及日照衰減。Village flow metres 以清冊記錄為準。O1976、O2287 位於 UV1，禁止統一讀 UV0。保持水面頂點不動。不改 E-3B 的完整水系相依與常駐管理。

## 四、程序化草地

- HVMeadowRenderer 使用 Grass_System_Data.json 的八個草叢原型 O1894 至 O1901、4096×4096 Non-Color 淨空遮罩及 sRGB 地表色圖，依實際 file 和 SHA 解析。禁止猜檔名。由 Blender XY = (-UnityX, -UnityZ) 換至 maskBoundsBlenderXY，底左為原點。按節點圖對像素座標做四角偏移取最小，範圍外拒絕。保留門檻與排除原因。
- 僅使用 O0987 的 Near 地面、O1430 採樣面及 O0687 草坪回填。O1430 在 E2 為無材質採樣載體，不能假設另有 extraTurf 子材質。相同根點禁止重複生長，不能重繪載體。依實際三角形求接地高度，排除陡面。固定空間種子，跨格及相機回訪位置可重現。僅在相機附近 220 m 內繪製，17 至 38 m 混入近景細草，42 至 206 m 依原曲線縮小，遠端淡出。採分批、快取、視錐及上限控制，草根與地表色融合，無碰撞。
- 離線測試實際遮罩、植草來源、八款覆蓋、批次上限、根鎖和重複性。道路、水面與房屋防草需要 Unity 目視複驗，禁止聲稱遮罩等同百分之百無穿模。

## 五、天氣與八組發射器

- HVDynamicFXManager 讀取 8 組 9,833 個來源點。positionsUnity 已轉換，禁止再鏡射。原始向量需先將 Blender 局部軸轉成 Unity，再套用 worldUnity 的線性部，不能將平移加在速度上。依 rate、phase、span、motion、gravity、radius 與 density 運行。Rain_Field 為相機周圍的雨域，其他水花、噴泉、屋簷和水車固定於來源，不可全部跟隨相機。
- 使用批次化粒子或 Billboard，分離常時水花與降雨觸發效果。加入雨量、濕潤度、風向風力、波速及草量控制。雨滴專用碰撞在 E2 未匯出，只能明列近似，不能復活 AW4_RainShelter，不能干擾玩家碰撞。停止時取消工作、釋放資源並復原環境。
- 在 Editor 的 Hidden Village 選單提供小樣區、全村、天氣與材質對照操作步驟，保留六個機位、44 條路線起點及原 11052 案例。

## 六、驗收與交付

交付 Hidden_Village_v78-B4.4E3C_Unity_Toolkit.zip，嚴格小於 50,000,000 bytes，包含完整專案、重建程式、中文手冊、提示詞、清冊和測試報告。原五包及既有組裝資料不重傳。由解壓副本重跑資料、批次與材質檢查。

以真實資料執行 Python 與正式 C# 純資料邏輯，檢查所有通道路由、材質引用、天氣參數、風場、草地及發射器。能取得編譯器時另行檢查 HLSL。分開列出離線資料測試、C# 型別檢查、Shader 編譯、Unity 6 Editor、GPU 及實機畫面。沒有 Unity 時不可宣稱無粉紅材質、著色完全等價、FPS 達標或 SRP Batcher 已實機通過。E-3D 保留樹種替換面板和自動巡檢，E-4 保留正式效能、行走與視覺驗收。
