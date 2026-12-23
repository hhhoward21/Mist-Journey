# 隱村 E-3C ｜ 從茶園試看材質與天氣

這是完整替代版工具包，包含 E-3A 的外部資料組裝與小樣區、E-3B 的串流和物理、E-3C 的材質與環境。請用新資料夾，不要覆蓋做過本地修改的舊 Unity 專案。舊版手冊和摘要保留作流程記錄，啟動方式與目前進度以本頁和 Validation/B4_4E3C_Summary.md 為準。

## 1　啟動

1. **已有 HV_Assembled**　保留它原來的位置，直接跳到第 3 步。資料內應有 E3_Binary、E1、E2 等目錄。不要把它放進 Assets。
2. **首次組裝**　將 README_E3A.md 第一節列出的五個 ZIP 放到 Prepare_Windows.cmd 同層或上一層。只解壓工具包。備妥 Windows Python Launcher、Python 3.10 以上及 NumPy，雙擊 Prepare_Windows.cmd，等候 PASS。程式會以 Tools/Inputs.json 的 SHA-256 核對五個原件。
3. 在 Unity Hub 加入 **HiddenVillage_Unity6_URP**，目標版本為 6000.0.62f1、URP 17.0.4、Linear。第一次開啟需還原 Unity 套件。請用支援 GPU Instancing 和 Shader Model 4.5 的顯示裝置。若編譯失敗，先看 Console 第一條錯誤。
4. 選擇 **Hidden Village → Control Panel**，選取 HV_Assembled 後按「預檢與重驗外部檔案」。預覽場景在第一次開啟時由 HVSetup 建立。未產生時使用 **Hidden Village → Setup or check preview project**。請勿將工具直接複製入其他製作中專案，初始化會設定此工具專案的 URP 與 Linear。
5. 開啟預覽場景，按 **Play**，在 Control Panel 選 B2 茶籬。開啟 **Hidden Village → Weather and Materials**，先按乾燥無風，再按強風與降雨。右鍵拖曳旋轉、滾輪縮放、R 復位。工具不會自動載入全村。
6. 全村測試請開 **Hidden Village → World Streaming**，選起點後按「啟動全村動態串流」。移動和步行見 README_E3B.md 第 3 節。先等周邊地形、模型及物理圈就緒，再判斷缺件。停止串流即可回到樣區。切換 E-3B 診斷模式或 Alpha-to-Coverage 前請先卸載樣區或停止串流。Alpha-to-Coverage 預設關閉，需要 MSAA。

## 2　先檢查這六個位置

| 機位 | 操作 | 觀察重點 |
| --- | --- | --- |
| B2 茶籬 | 切換無風與強風 | 茶籬接地、背光、葉緣、裁切、成排連續性 |
| A 跨谷水橋 | 緩慢變更流速與濕潤度 | 石拱投影、明渠流向、落水泡沫和橋面乾濕差 |
| B 村落與書院 | 進全村模式，在屋簷下開雨 | 室內濕度、穿雨、屋簷落滴、道路防草 |
| C 東北遺跡 | 在巨木下轉向和拉遠 | 鎖根、遠距切換、陰影邊緣及主執行緒時間 |
| D 活樹根橋 | 飛低等物理圈就緒再行走 | 兩片橋板、植被與水面不阻路 |
| E 靜湖與船屋 | 改變視角、晴雨及流速 | 深淺水、岸邊白沫、透明重疊和原 11052 踏面問題 |

全村測試再切換 44 條路線起點。保留 128 個門口與檢查基準，尚未完成全程實機巡走。預覽模式只含選定部件，單模型預覽停用草和噴濺，明確選取碰撞代理時使用診斷著色。重複啟停時檢查暫時太陽、天空、霧、草地與粒子是否回收。使用 Frame Debugger 檢查前向、深度、陰影和實例批次，再用 Profiler 檢查 CPU、GC、GPU、記憶體與分幀上傳。

## 3　參數與資料對應

| 路徑 | 輸入與實作 |
| --- | --- |
| Resources/HVSurfaceIndex.json | 以來源檔案及子網格序號查變體。每個變體含有效材質、影像名稱、投影、遮蔽通道、風場來源及水體設定。啟動時檢查 E2 規格雜湊與實際材質鍵 |
| HV_TriplanarLit | 依投影類型讀 UV、世界或物件座標、軸向比例和地表範圍。以法線加權三軸取樣，疊合粗糙度、高度與線性色。簡化光照採主方向光、環境光、霧與主光陰影 |
| HV_FoliageWind | 雙面、逆光透光、材質 Alpha 門檻、背面法線及風場。UV1 強度相位、UV2 柔性、UV3.x 根鎖、UV4.y 濕潤。缺少通道依局部高度或原 B42 葉尖屬性處理 |
| HV_MeadowGrass | O1894 到 O1901 共八款原型。O0987 近景、O1430 採樣載體與 O0687 回填取同一 XZ 的最高合格表面。使用固定種子、4096 遮罩、地表色與實際三角形。預設密度 0.38，220 m 外不繪製，38 m 內混入細草 |
| HV_WaterSuite | HVSurfaceIndex.WaterProfiles 指定八組色彩、吸收、流速和波幅。由深度、不透明貼圖、天空和 UV 流向重建水面。UV7 保存落差、泡沫、細波和接觸，UV1 是流向時禁止轉為風場 |
| HV_Sky、HV_Droplets | 程序天空和水面共用晴雨色調。八組來源使用輕量面向相機的水滴。只有雨域跟隨相機，全村物理就緒時使用 12 × 12 近場取樣估計雨遮。其他水花保留世界錨點 |
| 共用通道 | UV0 僅影像用途翻 V。UV5.xy 是 AW4 遮雨與遮日，UV6 是葉尖、風力和遮罩。缺遮蔽值以零代入。顏色與批次矩陣同序，每批至多 256。貼圖依內容 SHA 和色域共用 |

環境值只在 Play 期間調整。預設雨量 0、濕潤 0.83，方便觀察雨後狀態。降雨和濕潤度可獨立調整。小樣區快取估算上限 1,024 MiB，全村 1,536 MiB，兩者都不代表 GPU 或整台電腦的實際峰值。若負擔偏高，可先降低草量或從小樣區測試。若有載入錯誤，保留 Console 記錄並先卸載。不要覆寫素材。

## 4　重跑離線檢查

預設不必自行重新產生材質表。重新測試才需要 Python 的 NumPy 和 Pillow、.NET 8 SDK 和 Newtonsoft.Json。以下使用 Windows，在工具包根目錄以自己的資料路徑替代 HV_Assembled。Local 目錄用於新結果，不動原報告。

~~~bat
mkdir Local
py -3 Tools\compile_surface_rules.py HV_Assembled --output Local
dotnet run --project Tools\Checks\Headless.csproj -c Release -- HV_Assembled Local\Readback.json
dotnet run --project Tools\StreamChecks\StreamChecks.csproj -c Release -- HV_Assembled Local\Stream.json
dotnet run --project Tools\LookChecks\LookChecks.csproj -c Release -- HV_Assembled HiddenVillage_Unity6_URP\Assets\HiddenVillage\Resources\HVSurfaceIndex.json Local\Look.json
py -3 Tools\LookChecks\wind_audit.py HV_Assembled Local\Look.json
~~~

如另有 DXC 和對應的 Unity Graphics 標頭樹，可執行下列命令。第二個目錄內應有 Packages 子目錄和相應 URP、Core 的 ShaderLibrary。使用的 DXC 及 Unity 標頭未隨包分發。編譯器只檢查抽出的 HLSL，ShaderLab、Unity 專案匯入、平台變體剔除、SRP Batcher 和畫面仍要在 Unity 測。

~~~bat
py -3 Tools\LookChecks\check_hlsl.py "C:\Tools\dxc.exe" "C:\UnityGraphics" > Local\DXC.json
~~~

Validation 內含提示詞所列報告與新舊回歸資料。Toolkit_SHA256.txt 用於解壓後核對每個交付檔。E3A、E3B 的原始 SHA 清單只記錄歷史版本。
