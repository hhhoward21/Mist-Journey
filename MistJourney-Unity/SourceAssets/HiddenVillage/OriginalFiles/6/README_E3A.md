# 隱村  v78-B4.4E-3A  ｜  從五個 ZIP 開啟第一個小樣區

先跑組裝，看到 PASS 後再開 Unity。工具包含完整施工提示詞、專案、程式和驗收紀錄。原有模型、貼圖及 195 格二進位資料由本機組裝。第一次開專案時畫面空白屬正常現象，需在控制面板指定樣區。

## 1　整理下載資料夾

建議在 Windows 建立短路徑，例如 C:\HV。將下列五個原始檔放在一起，維持 ZIP 格式，檔名要相同。若瀏覽器在檔名加上「(1)」，請先核對版本再處理檔名。工具會以實際內容的 SHA-256 核對。

| 必備檔名 | 用途 |
| --- | --- |
| Hidden_Village_v78-B4.4E2_Unity_E1_World.zip | 分塊世界與碰撞資料 |
| Hidden_Village_v78-B4.4E2_Unity_E2_Prototypes_and_Instances.zip | 現行原型、放樣、組裝器與驗收基準 |
| Hidden_Village_v78-B4.4A_Shared_Libs.zip | 共用貼圖 |
| Hidden_Village_v78-B4.4B_Nature_Lib_C.zip | 增量自然資源貼圖 |
| Hidden_Village_v78-B3_Unity_Nature_Assets.zip | E2 指定重用的模型與貼圖 |

只解壓本次 Toolkit，讓 Prepare_Windows.cmd 與五包同層，或讓五包在它的上一層。此流程不需要 Blender A 包。不要把原始 ZIP、Tools、Validation 或 HV_Assembled 移入 Unity 的 Assets、Resources 或 Packages。

## 2　雙擊組裝

安裝 Python 3.10 或以上版本，包含 Windows 的 py 啟動器。命令提示字元可執行下列安裝與檢查。

~~~bat
py -3 -m pip install numpy
py -3 -c "import sys,numpy; print(sys.version,numpy.__version__)"
~~~

雙擊 **Prepare_Windows.cmd**。第一次會在工具旁建立 HV_Assembled，內含 E3_Binary。實測檔案總量約 1.76 GB。建議另留足夠空間給 Unity 套件、Library 與之後重建時的備份。成功時會列出 PASS、195 格、257271 筆放樣及 4179 個網格。舊版組裝若與這份資料不符，改用新的輸出資料夾。請保留五包，重新驗證時仍需讀取。

在命令提示字元切換至含 Prepare_Windows.cmd 的資料夾後，也可自行指定路徑。

~~~bat
py -3 Tools\assemble_and_compile.py --input "C:\HV" --out "HV_Assembled"
py -3 Tools\assemble_and_compile.py --input "C:\HV" --out "HV_Assembled" --verify-only
~~~

只需要重驗時使用第二行。重跑第一行會驗證已存在的 E2 資料，重新生成 E3_Binary，成功後保留原產物於 E3_Previous_時間戳。不要在預覽執行期間重建。

## 3　Unity Hub 開啟

1. 在 Unity Hub 加入 **HiddenVillage_Unity6_URP** 目錄。它包含 Assets、Packages 和 ProjectSettings。目標為 Unity 6000.0.62f1、URP 17.0.4。初次開啟需讓套件管理器下載相依項目。
2. 編譯後，初始化器會建立 Renderer、URP 資產、診斷材質和 Scenes/HV_Preview.unity。若沒有自動建立，在上方選單執行 **Hidden Village → Setup or check preview project**。程式不會自動把全村匯入。
3. 開啟 **Hidden Village → Control Panel**。預設使用專案旁的 HV_Assembled，亦可選取實際資料夾。手動選取的路徑會保存在本機，按「使用預設路徑或 HV_BUNDLE_PATH」即可改回環境變數或相鄰目錄。
4. 先按「預檢與重驗外部檔案」。建議試讀格號 1_4。純靜態格 -7_-3 會顯示零放樣，這是正確結果。
5. 按「開啟預覽場景」後按 Unity 的 **Play**。切回控制面板按 **B2 適配茶籬**，再切到 **Game** 看畫面。第一個測試只需四個不同網格。再試 A 水橋、B 村落與書院、C 東北遺跡、D 活樹根橋、E 靜湖與船屋。右鍵拖曳旋轉，滾輪縮放，R 復位。
6. 可輸入模型 ID **O0187** 檢查單一原型。切換時保留上一個成功的樣區直到下一個準備好。可隨時取消載入、卸載樣區或停止 Play。出錯請看 Console 及面板訊息。

診斷畫面只檢查尺寸、位置、基本顏色和指定部件。六處都是有限樣本，實例暫取 LOD1，未載入的周邊可能留白。可直接確認的底色圖才會套用，其餘用基本色與頂點色。靜湖未呈現完整透明水面，植物未接正式風場。按下 Play 仍需手動選擇樣區。這個版本尚未做全村串流、玩家行走或 GPU 效能驗收。

## 4　錯誤排查

| 看到的現象 | 處理方式 |
| --- | --- |
| Missing or mismatched frozen input | 先看錯誤指到哪個檔案。按 Tools/Inputs.json 查檔名、大小及雜湊。無須解壓原五包 |
| 找不到 Verification.json | 指到 HV_Assembled 根目錄，不能選到 E3_Binary 或 ZIP 資料夾 |
| 找不到 py 或 numpy | 檢查 Python Launcher，確認 py -3 可執行且該版本能 import numpy |
| 沒有 Hidden Village 選單 | 先看 Package Manager 和 Console 第一個編譯錯誤。確認加入的是工具包內專案，且 Newtonsoft、URP 完成下載 |
| 只有背景色 | 確認開著 HV_Preview 並進入 Play，選定樣區，查看 Game 與面板讀取狀態 |
| 快取容量不足 | 先卸載再試小樣區。384 MiB 為資源快取的估算上限，不能視為整體記憶體上限 |
| 有粉紅材質或顯示 Shader 錯誤 | 停止 Play，檢查 URP 設定及 Console 中第一個 Shader 編譯錯誤。離線回讀未驗證 GPU 渲染 |

## 5　重跑離線檢查

Linux 用 python3 取代 py -3，換成實際路徑。C# 追加測試只需要 .NET 8 SDK 和 Newtonsoft.Json，正常使用 Editor 不需要另裝 .NET SDK。

~~~bat
py -3 Tools\Checks\negative_cases.py HV_Assembled
dotnet run --project Tools\Checks\Headless.csproj -c Release -- HV_Assembled CSharp_Local.json
~~~

Validation 是交付時的離線紀錄。HV_Assembled/E3_Binary 是本機實際執行資料。Tools/Format.md 列出二進位格式、座標及交接規則。Validation/Contracts 下保存離線生成的索引快照，供檢查和下一階段交接。原始路線、圖檔和模型請從外部組裝結果取得。

E-3B 處理執行期串流、動態 LOD、分批繪製及實體碰撞，E-3C 還原正式材質與特效，E-3D 處理樹種熱換與巡檢，E-4 才在目標電腦量測效能及角色通行。歷史點 11052 位於南側船屋，已保留原始狀態。
