# 隱村 E-3B　第一次啟動

本包可單獨解壓。保留原始五個 ZIP 及舊專案，E-3B 不用覆蓋 E-3A。建議先用短路徑，例如 C:\HV\E3B。

## 1　先確認外部資料

**已成功組裝 E-3A**　可直接使用既有 HV_Assembled 目錄。放在專案 HiddenVillage_Unity6_URP 旁，或在控制面板指定位置。首次啟動全村前會檢查檔案，無須再複製五包到 Unity 內。

**還沒有組裝**　解壓工具包。把下列五個 ZIP 原封不動放在 Prepare_Windows.cmd 同一層或上一層。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

電腦需具備 Python 3.10 以上及 NumPy。先在命令提示字元執行 `py -3 -m pip install numpy`，再雙擊 Prepare_Windows.cmd。等待 PASS。生成的資料約 1.76 GB。更多路徑和重建選項請看 README_E3A.md。不要將 HV_Assembled、五個 ZIP 或整包工具解壓進 Unity 的 Assets。

## 2　進入 Unity

1. 使用 Unity Hub 加入本包的 HiddenVillage_Unity6_URP，目標 Unity 6000.0.62f1、URP 17.0.4。等候套件下載及首次編譯。使用全新專案可避免沿用舊版產生的預覽場景。
2. 在 **Hidden Village → Control Panel** 選取 HV_Assembled 並執行預檢。若首次初始化未生成場景，執行 **Hidden Village → Setup or check preview project**。預覽場景由編輯器生成，交付前沒有執行 Unity。
3. 開啟 **Hidden Village → World Streaming**。可按「預檢並在 Scene 顯示分區」查看編輯模式的分區規劃。青色是物理圈、綠色是地形近景範圍、灰色是遠景範圍。線框投影在高度零，僅供定位。
4. 在此面板按「開啟預覽場景」，再按 **Play**。可先在 Control Panel 試載 B2 茶籬，或回到 World Streaming，選擇起點並按「啟動全村動態串流」。全村模式會停止小樣區，避免重複繪製。
5. 如果沿用舊版產生的場景，可在 Play 時使用面板的「為既有 E-3A 預覽場景啟用串流元件」。若發現材質異常，請先檢查 Console 的第一個編譯錯誤與 URP 設定。不要更改原始資源。

## 3　操作與檢查

| 操作 | 功能 |
| --- | --- |
| 右鍵拖曳、WASD | 在 Game 視窗轉向和移動 |
| Q、E、左 Shift | 飛行下降、上升、加速 |
| 前往選定起點 | 切換水橋、村落、茶籬、東北遺跡、根橋、靜湖 |
| 飛至路線起點 | 由 44 條路線中選一條，使用第一個控制點定位 |
| F 或切換步行 | 周圍物理格就緒、12 m 內有支撐且膠囊空間足夠才可落地。高處請先飛低，或選一條路線 |
| 接縫保守模式 | 以原近景保留有邊界風險的地形來源。預設關閉，開啟後可能增加載入量 |
| 停止串流並卸載 | 取消工作、釋放物理和視覺資源，恢復小樣區模式 |

請先看面板的「等模型」、「讀取」、「等候」及「失敗」。第一輪世界底層逐組顯示需時間，尚未準備好的項目可能暫時空白。可在預覽攝影機的 HVWorldStreamer 元件調整並行數、每幀啟用量、時間預算與快取。預設分別為 2、1、3.5 ms、1536 MiB。快取預算只統計受管資源的估算成本。啟動後更動容量需重新啟動串流。單次上傳與 MeshCollider 烘焙不能中途打斷，面板另列超時幀。數值無法代表作業系統或 GPU 的總用量。

### 建議的 Unity 實測順序

- **跨谷水橋**　沿水橋進退，在地標群的切換距離附近來回。查看完整拱橋、水道與相依水面，確認沒有短暫消失或重疊。
- **茶園與村落**　檢查植株距離門檻、顏色、屋簷與道路。這一版有頂點色、個別色與診斷材質，正式水面、雙面葉片細節、風場與投影待 E-3C。
- **東北遺跡**　負擔最重。等模型載入穩定後記錄 Profiler、Frame Debugger、GPU 及記憶體，再進行快速轉向。禁止以離線三角面估算代替 FPS。
- **活樹根橋**　接近橋板後測試步行和轉頭，確保足下實體連續，Frame1261 的 O0896 不應啟用。
- **靜湖與船屋**　11052 為歷史缺少近地支撐的位置，保留原況。此版本不會補路或自動修復。
- **地形**　切換保守模式檢查近遠層交界。地形邊線報告比較端點和中點，未涵蓋所有材質縫、拓撲或真實像素。
- **停止與重啟**　多次切換定位後停止串流，檢查 Console、場景內暫時物理物件及資源回收。遊戲模式中的 FPS、陰影、Unity 6 編譯與實際碰撞仍需測試。

## 離線重驗

在工具包根目錄執行。Python 腳本使用 NumPy。兩個 C# 測試專案使用 .NET 8 SDK 與 Newtonsoft.Json。只有額外重驗才需要 .NET SDK。使用外部資料夾時將 HV_Assembled 換成對應路徑。

~~~bat
py -3 Tools\assemble_and_compile.py --input "C:\HV" --out "HV_Assembled" --verify-only
dotnet run --project Tools\Checks\Headless.csproj -c Release -- HV_Assembled Local_Readback.json
dotnet run --project Tools\StreamChecks\StreamChecks.csproj -c Release -- HV_Assembled Local_Stream.json
py -3 Tools\StreamChecks\TerrainEdges.py HV_Assembled > Local_Edges.json
~~~

完整資料分區規範在 Tools/Format.md。E3A_Original_SHA256.txt 記錄舊版原件，現在版本的檔案雜湊以 Toolkit_SHA256.txt 為準。主要驗收結果請看 Validation/B4_4E3B_Streaming_Audit.json 和 Validation/B4_4E3B_Summary.md。
