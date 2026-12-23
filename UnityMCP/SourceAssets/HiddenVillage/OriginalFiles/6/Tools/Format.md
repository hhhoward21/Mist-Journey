# HVC3 v1 格式與交接規範

所有數字以小端序儲存。格子以 Unity 公尺座標定位。格號依序為 floor(-x / 128) 和 floor(-z / 128)。子格使用 floor(-x / 32) mod 4 加上 4 倍的 floor(-z / 32) mod 4，餘數取 0 至 3。負數不可直接截斷。範例檔名為 1_4.hvcell。

## 128 bytes 檔頭

| 位移 | 格式 | 意義 |
| --- | --- | --- |
| 0 | char[4] | HVC3 |
| 4 | u16 × 2 | 版本 1、檔頭長 128 |
| 8 | i32 × 2 | 格號 cx、cz |
| 16 | u32 × 2 | n 筆放樣、b 批 |
| 24 | u32 × 5 | 批次、記錄、矩陣、顏色、附加資料的絕對檔案位移 |
| 44 | u32 × 2 | 附加資料總 bytes、整檔 bytes |
| 52 | u32 × 3 | 記錄 32、矩陣 48、顏色 16 |
| 64 | byte[32] | 欄位清零後，計算整檔 SHA-256 |
| 96 | byte[32] | 保留為零 |

總計 195 格。空格仍有完整檔頭，n 和 b 皆為 0。各區緊接在前一區後方，起始位移皆為 16 的倍數。附加資料逐列 8 bytes 對齊。C# 讀入單檔上限 128 MiB，n 最大 257,271，批次數不得大於 n。另由全域表記錄實際整檔雜湊。

## 資料區順序

| 區段 | 每筆 | 欄位順序 |
| --- | --- | --- |
| 批次 | 48 bytes | 6 個 u32 為 family、負行列式旗標、起始列、筆數、碰撞模型、子格。6 個 f32 為世界 AABB 下界 XYZ 與上界 XYZ |
| 記錄 | 32 bytes | 8 個 u32 為 family、sourcePoint、matrixRow、seed、碰撞模型、負行列式旗標、附加資料相對位移、附加 bytes |
| 矩陣 | 48 bytes | 12 個 f32，3 × 4 row-major。依原始 WorldMatrices.f32 逐筆複製，補末行 0、0、0、1 |
| 顏色 | 16 bytes | 4 個 f32 線性 RGBA。沒有顏色用白色，不能截斷超過 1 的值 |
| 附加資料 | 變長 | 10 個 f64，依序為原來源位置 XYZ、四元數 XYZW、縮放 XYZ，隨後接主體的 extraLayout。每個欄位是指定長度的 i64 或 f64 陣列 |

全域表 Global_String_and_Family_Table.json 的 families 以 0 起算，models 和碰撞模型外部編號以 1 起算，碰撞 0 表示沒有。模型陣列索引需扣 1。物種、LOD、breaks、pickIndex、host、viewLimit 均在 family，null 表示沒有額外距離限制。保留 63 個空槽，不能重排。原始唯一鍵為 host 與 sourcePoint。seed 是 UTF-8 的 host + "/" + sourcePoint 的 SHA-256 前四 bytes 小端 u32，不作唯一鍵。每批至多 511 筆，依三層模型聯集計算外擴的保守世界包圍盒。此處統計的是候選批次，並非 GPU 的 Draw Call 數。

## 幾何與後續施工

- 讀取 Resolved_Models.json，舊骨架有四個來源拆成 11 個檔案。glTF 頂點與節點位移各自只鏡射 X 一次，三角索引交換第二與第三點。世界矩陣已是 Unity 座標，不能反射或再次加格心。最終為放樣矩陣乘以節點平移。
- Vertex_Channel_Manifest.json 按原檔記錄 UV 名稱與 AW4 存在旗標。普通影像 UV0 翻 V，流向 UV0 及所有 UV1 至 UV4 不翻。O1976 與 O2287 將流向放在 UV1。UV5 的 XY 分別為遮雨、遮日數值，缺少的分量補零，皆缺時不新增 UV5。其他自訂屬性保留在 C# 解碼結果，診斷用 GPU 網格只上傳本階段需要的通道。
- Render_Ownership_Manifest.json 指定唯一顯示管理者。visible 表示有資格顯示，並不代表所有細節層同時啟用。E-3B 需依格切換地形、依完整群組處理地標與水系，同一 URI 遠近共用時保留同一個資源。舊地標歷史表不能二次生成實例。Frame1261 保留目前板面，禁用重複代理。
- Handoff.json 的 carriers 為 16 個特效宿主。allSystemCarriers 另含 O1430，共 17 個來源、26 個檔案。可見地面 O0987 與 O0687 不可誤刪。發射位置讀 E2/Streaming/Dynamic_FX_Emitters.json 的 positionsUnity，原始參數由 pointsLocalBlender 解析。雨滴碰撞專用幾何尚未匯出。
- 98 個物種與組件的來源分類在 swapRoles。整株、枝端、巨木葉團、樹幹與複合物不可混用。E-3D 的 Tree_Species_User_Overrides.json 需獨立於原始槽位表。整株補償 s = heightM / newHeight × heightScale，y = baseY − newBaseY × s。矩陣次序 M × T × S。
