# 隱村 v78-B4.4E-1 重建與驗收

## 使用已交付場景

將新版 A 及原 B、C 內容合併在空白目錄，保留 `lib/` 和 `textures/`。從根目錄開主場景，外庫只提供連結。場景屬性 `HV_Flora_LOD_Mode` 為 0 或 1。只使用 Geometry Nodes 及原生單屬性驅動，不需安裝外掛即可使用分級功能。使用腳本設定數值後須呼叫 `scene.update_tag()` 和依賴圖更新。

## 完整重建

工作站使用 64 位元 Linux、Blender 4.3.2、Python 3.11 或以上、NumPy、SciPy、Pillow、g++ 與 Bash。Blender 的 Python 需含 NumPy。測試時使用 CPU，保持有足夠的可用記憶體及暫存空間。使用新的空白工作目錄並放入三個來源包，請勿把輸出 A 當作原始輸入。

- `Hidden_Village_v78-B4.4B_Scene_Light.zip`
- `Hidden_Village_v78-B4.4A_Shared_Libs.zip`
- `Hidden_Village_v78-B4.4B_Nature_Lib_C.zip`

在上述工作目錄呼叫解壓後的腳本。

```bash
bash /path/to/unzipped/work/blender-v78/build.sh
```

`base/` 保存解壓的基準檔。相依資產複製至 `E/` 後，僅寫入新主檔與新衍生庫。記錄存至 `test/`，新交付包位於 `out/`。腳本會重做所有 Blender 評估及十四次原生渲染。時間及記憶體是量測值，每次執行都可能不同。建置的數值與幾何以驗收紀錄為準，Blender 另存時的檔案雜湊不保證相同。人工判圖備註來自本次交付，若改過參數請重看新圖並更新 `review.md`。

## 處理順序

1. `inputs.py` 核對相依檔及舊報告。`inspect44e.py` 逐一檢查 A 內的完整原型與 C 的 L0。分類及放樣由舊 A 內的 CSV 讀取。舊 A 的放樣名單固定，其他專案版本不得直接沿用。
2. `regression.py` 執行原始基準量測。`measure44.py` 按宿主記錄評估網格、有效槽位、世界矩陣及遮蔽值。`route44.py`、`b4_routes.cpp` 和 `assets/` 沿用原有動線取樣。`safety44.py` 在拋棄式進程測試材質、雨滴與樹冠，測試隱藏狀態不會寫入場景。
3. `crowns.py` 只在現行適配茶灌木與杜鵑的複本上選擇原葉叢。保留極值與各材質代表葉群後，按空間與葉面面積選樣，適度放大留下的葉群維持體積。`bank.py` 以三維邊塌縮減面，另行保留細小色槽錨點，對齊原邊界，不修改原始 L0。外庫的材質複本移除指向整個場景的天氣驅動，使用該類材質的散佈器透過 Replace Material 重新套用原場景的動態材質。
4. `tier.py` 和 `wire.py` 以相對於宿主的活動相機計算距離，保留原本的選擇、旋轉與縮放。切換帶使用固定空間雜訊錯開根點，不保有前一影格記憶。先驗證 Force 模式，確認舊 Mesh 無其他使用者，才清除重複資料。`retain.py` 保留原型的作者空間變換評估引用，僅取 Object Info，沒有新增可見實例。
5. `validate.sh` 逐模式啟動新進程。`post.py`、`survey.py` 與 `views.py` 分別執行重開及三態回歸、逐機位面數與耗時統計、原生算圖。實例依評估後 Mesh 指標統計，避免不同 LOD 共用相同宿主名稱時的誤計。全場展開量包含未進鏡頭的實例。渲染不會烤死這些實例。
6. `audit.py --data` 可只執行資料核對。執行 `audit.py` 會產生對照頁、JSON 與摘要，`package.py` 依白名單打包並檢查檔案大小及 CRC。

若想重新測試轉換後的檔案，可在這次重建的工作目錄執行以下命令。需保留基準檔及 `test/`。

```bash
bash E/work/blender-v78/validate.sh
python3 E/work/blender-v78/audit.py
python3 E/work/blender-v78/package.py
```
