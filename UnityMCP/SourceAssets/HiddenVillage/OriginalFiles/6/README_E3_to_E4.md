# 隱村 E-3D ｜ 從外部素材到 Unity E-4 本機巡檢

本包已包含 E-3A 組裝器、E-3B 串流、E-3C 材質環境和 E-3D 互動工具。舊版手冊供查詢各模組，現行入口以本頁為準。此專案獨立使用，建議解壓至全新短路徑，避免覆蓋自己的 Unity 專案。編輯器首次初始化會設定本專案使用 Linear 與 URP。

## 1　準備外部資料

已有通過驗證的 HV_Assembled 資料夾可直接使用。保留原位置，無須再執行 Windows 組裝程式。資料夾下要能看到 Verification.json、E1、E2 和 E3_Binary。

首次組裝請將下面五包維持原名、原始壓縮格式，放於 Prepare_Windows.cmd 同層或它的上一層。Windows 需 Python Launcher、Python 3.10 以上及 NumPy。雙擊 Prepare_Windows.cmd，看到 PASS 再開啟專案。版本雜湊見 Tools/Inputs.json。組裝與檢查細節見 README_E3A.md。

- Hidden_Village_v78-B4.4A_Shared_Libs.zip
- Hidden_Village_v78-B4.4B_Nature_Lib_C.zip
- Hidden_Village_v78-B3_Unity_Nature_Assets.zip
- Hidden_Village_v78-B4.4E2_Unity_E1_World.zip
- Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip

只解壓本次工具包。不要把外部資料、整包 ZIP、工具或新樹放進 Assets。組裝器會建立約 1.7 GiB 的資料，另留 Unity 的匯入及快取空間。Blender 母檔無須交給此工具。

## 2　開啟與試載

1. 在 Unity Hub 加入 **HiddenVillage_Unity6_URP**，目標版本 6000.0.62f1、URP 17.0.4。首次開啟需要還原套件。若有 Console 錯誤，先看第一條。若未生成預覽場景，執行 **Hidden Village → Setup or check preview project**。
2. 開啟 **Hidden Village → Start Here - E3D**。按第一個設定按鈕，指定 HV_Assembled 並按「預檢與重驗外部檔案」。回到主視窗開啟預覽場景後按 **Play**。首次進入不會自動載入整村。
3. 建議先試 **B2 茶園梯田**。點「只啟動指定試點」，待模型就緒再看葉片。試點固定在相機起始格周圍的九格，並依設定保留完整地標與必要水系。部分跨區資產會超出九格。試點只在中心格開放步行，邊界外空白屬預期。換試點前請按「停止串流並卸載」。

| 組別 | 機位 | 檢查要點 |
| --- | --- | --- |
| A | 跨谷水橋、水運儀象台 | 石拱、明渠、上游水道、飛沫和乾濕 |
| B | 村落書院、茶園梯田 | 房屋組件、櫻花道、茶籬、草地和門口 |
| C | 東北巨木林、活樹根橋 | 獨立樹冠、林下草叢、橋板和陰影 |
| 對照 | 靜湖與船屋 | 透明疊層、岸線和歷史缺踏面 |

需要快速比對時保留 **Control Panel** 的六個原始小切片。它們只載入代表性部件，顯示原始樹種。近場九格和全村均使用真正的串流繪製程式。天氣請在 **Weather and Materials** 調整。自由飛行操作為右鍵轉向、WASD 移動、Q / E 下降及上升、左 Shift 加速。全村可在 **World Streaming** 飛至路線起點，待物理圈就緒按 F 測步行。路線已含眼高。

## 3　全村與實機報告

在主視窗停止試點，選「啟動全村動態串流」。第一次建議沿用原樹，以便建立比較基準。先確認 Console、等模型、失敗、讀取和物理就緒資訊。巡檢前請切回飛行模式，讓 Game 視窗正常執行。請勿在巡檢時更換天氣、模型、解析度或切換焦點。

- **快速巡檢**會停在七機位，然後檢查六處歷史水岸點。每個機位預設等載入穩定、暖機 30 幀、量測 120 幀。預設等候上限 90 秒，可在攝影機的 HVRuntimeTelemetryExporter 組件調整。逾時明列 TIMEOUT。
- **完整巡檢**再依序巡航 44 條路線的 28,994 個視點與 128 個門口的 1,152 點。移動階段每幀一個樣本，共需至少 30,146 個取樣幀，跨格與路線切換另需等候。此模式用光學路線和碰撞查詢，仍需手動確認角色操控、台階與跨水處。
- 報告檔名為 **B4_4E4_Unity_Live_Report.json**。點「顯示本機報告資料夾」。每次執行各有獨立目錄。Windows 預設位於 %USERPROFILE%\AppData\LocalLow\Hidden Village\Hidden Village E3D\HiddenVillage\Reports 下，以面板顯示的路徑為準。需要中止請先按「取消並保留部分結果」，等寫入完成再離開 Play。直接關閉 Unity 可能遺失測量。
- 交接 E-4 時請提供本機報告、Console 首條錯誤及有問題的 Game 畫面。報告內 COMPLETED 代表流程走完。請另外檢閱 issues、probeExceptions、historical、physicsCoverageComplete、固定機位和分區資料。快速模式不具備全路線覆蓋。
- 六個歷史點為 v38-lantern-cape 的 5197、5240 及 v39-south-boathouse 的 11052、11053、11169、11195。原始中心垂直探針六處都無近距支撐，四向偏移後五處有支撐，11052 仍缺。保留原位置。Unity 查詢依實際 Collider、法線與背面規則，和 E2 雙精度三角形測試可能有差異。
- 中心和四向 ±0.12 m 的射線查眼下 0.5～3 m、法線垂直分量絕對值至少 0.3 的表面。膠囊半徑 0.36 m、高 1.885 m、中心位於眼下 0.6425 m。contact 可能包含地板接觸。blockedSweep 記錄同一路線連續樣本的掃掠命中。請對照實際步行，不能直接把所有命中都視為不可通行。
- Draw Calls 來自可用的 ProfilerRecorder 計數器。instanceSubmissionsMean 為程式發送的實例批次，包含草地與特效。非託管用量只有估值，缺少的精確資料為 null。移動階段包含物理測試和載入開銷。此工具尚未在 Unity 6 實機跑過。

## 可選功能　試換自己的新樹

開啟 **Hidden Village → Tree Species Swapper**，讀取映射。工具在 HV_Assembled 旁使用 **HV_UserTrees**。資料夾內可放自有樹木與設定，來源 E2 映射保持唯讀。新版每次啟動都保留原樹。

1. 在已經啟動的限定試點或全村，以 E-3C 材質模式開啟樹種面板。選 67 個可用槽之一。其餘 31 個鎖定。原本 150 株櫻花分布在 Cherry_A 至 Cherry_J，未在道路以外新增任何櫻花。
2. 選擇「為此槽建立混種清單」，新增一組外部樹木，指定三個 GLB，設定正數權重。單品種替換請移除 original。若保留原樹權重 3 與新樹權重 1，每筆約有四分之一的機會選新樹，實際數量取決於固定雜湊。選項高度倍率優先於槽位倍率，original 永遠使用原矩陣。
3. 先「只驗證設定與三層模型」，再「驗證並儲存外部設定」。舊設定會留備份。按「Play 套用目前清單」或「Play 重讀磁碟設定並套用」。請看面板成功訊息與本幀替換數量。載入錯誤時保留上次結果。可按「立即還原全部原樹」。暫時熱換不改寫模型、碰撞或放樣。
4. Examples 內有空白設定與 Cherry_Mix.example.json。自行編輯時請將範例另存為 HV_UserTrees/Tree_Species_User_Overrides.json，模型路徑以該目錄為基準。範例不含外部美術模型。不要覆蓋 E2/Config 下的映射。

### 模型相容範圍

- 靜態、自包含、未壓縮 glTF 2.0 GLB，Y 軸朝上，建議以公尺製作，樹幹中心對齊局部 XZ 原點。各層保持同一水平錨點。支援一般節點與 TRS、仿射矩陣、三角形、頂點色、基色與內嵌 PNG 或 JPEG 的 UV0。葉片請用 MASK。樹皮材質名稱含 trunk、wood、bark 或樹幹時，實心木質部分不使用葉片風場。
- 不接受骨骼、動畫、變形目標、BLEND、外接基色圖、Draco、需要額外擴充的模型及越界路徑。一般材質只映射基色與裁切，額外法線、金屬粗糙與特殊效果沒有完整移植。這是視覺替換，樹幹變粗、樹冠變寬時請檢查和原有碰撞的落差。
- 單檔讀取上限 96 MiB，整批解碼估算上限 256 MiB，每槽最多 32 種選項。提交前新舊模型會短暫共存。實際 RAM、VRAM 另計。腳本核對高度與樹根精度，無法保證任意外部模型的水平原點、風格或接地皆合適。
- 更換後若要作正式對照，請分別產生原樹和新樹的完整報告，保留設定及其雜湊。自有 GLB 只在本機使用。

## 選用離線重驗

在工具包根目錄執行。前序重驗見 README_E3A、README_E3B 和 README_E3C。以下使用 .NET 8 SDK、Newtonsoft.Json 和 Python。傳入實際的 HV_Assembled 目錄。最後一行需要 Unity 已經寫出的實機報告。

~~~bat
dotnet run --project Tools\SurveyChecks\SurveyChecks.csproj -c Release -- HV_Assembled Local_Survey.json
py -3 Tools\SurveyChecks\crosscheck.py HV_Assembled Local_Survey.json
py -3 Tools\check_live_report.py "完整路徑\B4_4E4_Unity_Live_Report.json"
~~~

完整清冊與驗證紀錄位於 Validation。各版的舊雜湊只對應歷史檔。本次交付的檔案清單以 Toolkit_SHA256.txt 為準。
