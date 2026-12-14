# CabinetFlow 0.2 — Rhino 8 系統櫃生成外掛

在「尺寸」選擇衣櫃、書櫃、餐邊櫥櫃、廚房地櫃、廚房吊櫃或鞋櫃，按「套用範本」。這些是設計起點，請按現場尺寸調整。在「分格」設定格數，於「配件」逐格選門片與層板。

- CabinetFlowSheet 選一櫃，指定圖面左下角。在目前圖層產生世界 XY 靜態群組，含平面開門弧、外立面與內立面。V 字尖端指鉸鏈側。標高相對插入點，W、D 為櫃身尺寸，H 含檯面。圖為配置示意，未做遮線處理，修改後需刪舊圖重出。dist/Sheets.3dm 為六組圖例，請切至 Top 並 Zoom Extents。
- CabinetFlowSchedule 匯出文件內可列舉的外掛櫃體及合計。門片按扇計，層板不含抽屜上蓋，抽屜不含格狀抽盤。板材按單面淨面積估算，檯面分列，不含五金、損耗與封邊。請以新增指令建立獨立櫃號，直接複製會重複 ID。
- 0.2 已在 Rhino 9 暫存文件驗證圖面幾何。Rhino 8 互動介面與全案 CSV 仍待實機驗收。

## 安裝與開始

1. 解壓縮整份資料夾，保留 `load-plugin.py` 與 `dist/CabinetFlow.rhp` 的相對位置。
2. 在 Rhino 8 執行 `RunPythonScript`，選擇 `load-plugin.py`。或在 Rhino 外掛管理員載入 `dist/CabinetFlow.rhp`。
3. 執行 `CabinetFlow`，設定尺寸、櫃體、分格及配件，按「確認／生成」，指定左前下方原點。
4. 前方為局部 **-Y**，寬度沿 +X，高度沿 +Z；旋轉角度繞世界 Z 軸。所有輸入是 **mm**，自動換算文件單位。
5. `CabinetFlowDemo` 可生成 1800×2400×600 mm 三格展示櫃。

當同一個 Rhino 工作階段曾載入舊版 `.rhp`，請保存工作並重啟 Rhino，以使用替換後的最新版；.NET 不會直接熱更新已載入的外掛組件。

## 指令

| 指令 | 用途 |
|---|---|
| `CabinetFlow` | 繁體中文六頁參數介面，新增櫃體 |
| `CabinetFlowFromBox` | 依所選物件世界軸向包圍盒取得寬深高；原物件保留 |
| `CabinetFlowEdit` | 選任一板件，載入該櫃參數並替換舊板件 |
| `CabinetFlowMove` | 指定新原點，更新位置與所有板件資料 |
| `CabinetFlowMotion` | 輸入「開啟」或「關閉」，門片 90° 開合／抽屜拉出示意 |
| `CabinetFlowCheck` | 檢查參數板件相交、板材面積及物件與保存參數的一致性 |
| `CabinetFlowBOM` | 匯出 UTF-8 BOM CSV，尺寸為 mm |
| `CabinetFlowDemo` | 建立範例並在 Rhino 驗證封閉實體 |

## 第一版支援

- 寬、高、深、離地、Z 軸旋轉角；高度含底座，不含另加檯面。
- 左右側板、頂底板、背板、踢腳板、檯面。側板落地，頂底板夾於側板間。
- 1～20 個等寬直向櫃格；每格獨立設定配件。
- 淨空等距層板；左開／右開／雙開門；內嵌／外蓋前板。
- 底部抽屜堆疊，設定抽數、每抽高度、上／下指縫。指縫只出現在抽屜介面，外端保留一般門縫。
- 吊衣桿 30×15 mm 與兩端支座的簡化幾何；軸心距櫃頂內側 60 mm。
- 格狀抽盤：橫向／深度格數、側板高度；橫隔板在縱隔板處斷開，避免實體相交。
- 板件依類別分層、整櫃群組；四組顏色；材質／長邊方向資料。
- 每片板件保存相同櫃體 JSON 參數與櫃體 UUID；`.3dm` 保存、重開後可選板件編輯。
- 先建立有效幾何再替換舊件；Undo 可回復。鎖定板件／圖層時拒絕更新。
- 尺寸與配件組合驗證、接觸不算碰撞；拆單前偵測板件遺失、位置或體積偏離保存模型。

門片與抽屜不能同時佔用同一格；吊衣桿與等距層板不能同格；格狀抽盤使用獨立空格。抽屜上方有層板或吊衣桿時，自動加抽屜上蓋板。

## 使用與拆單限制

- 這是可運行的第一版建模外掛，尚非完整工廠加工軟體。
- 此版分格是等寬直向櫃格，層板在格內等距。參考圖的任意點格、八種分割線、單片精準定位、任意嵌套櫃格及即時滑鼠預覽留待下一版。
- 五金為幾何示意；未建鉸鏈杯孔、滑軌、層板孔、背板槽、封邊、板材加工補償或可調腳。吊桿與支座未建立真實跑道截面／U 形托杯。
- 木紋方向目前是資料欄位；表面是顏色，沒有 UV 自動對紋、吸管或貼圖旋轉。
- 開合是靜態示意，沒有連續動畫、機構約束或運動碰撞檢查。開啟狀態的拆單仍以閉合參數計算。
- 碰撞檢查針對該櫃閉合參數生成的軸向板件；不包含其他櫃、牆面或外部物件。
- 用 `CabinetFlowMove` 移動，用編輯介面的旋轉角改朝向。直接用 Rhino 原生 Move/Rotate/Scale 或控制點改板件，不會更新 JSON；拆單會拒絕可檢出的差異。重新生成會恢復保存參數。
- 不支援沿斜向施工平面、任意曲面或旋轉方塊辨識。`FromBox` 使用世界軸向包圍盒，原方塊可自行隱藏。
- CSV 每件一列；長／寬／厚依三尺寸大小排序；面积为單面矩形板材面積。五金不列入 UI 板材面積，但 CSV 保留五金個別列。不是採購耗損量或切割排版。
- 幾何一致性檢查使用封閉實體、體積與包圍盒，不能辨識所有維持相同體積與包圍盒的手動形狀修改。
- VisualARQ 依使用者決定暫不整合。Windows 使用相同 RhinoCommon/Eto 程式，但目前實機驗證只在 Mac Rhino 8。

## 驗證與交付內容

- `dist/CabinetFlow.rhp`：Rhino 8 .NET 外掛。
- `dist/CabinetFlow-Demo.3dm`：43 個封閉實體的三格範例，含編輯參數。
- `dist/CabinetFlow-Demo.csv`：範例板件明細。
- `dist/rhino-verification.json`：Rhino 內的生成、重建與檔案重讀驗證。
- `src/`：可修改的 C# 原始碼；`tests/`：核心尺寸／碰撞測試。

模型測試：72 項斷言通過，涵蓋櫃體、層板、兩種門片、上／下指縫、格狀抽盤、吊衣桿、檯面與非法尺寸。
Rhino 實機：43 個有效封閉實體，0 對碰撞；連續重建仍為 43 件；3dm 重讀維持 43 件與 JSON；mm 參數轉公分文件驗證成功。

## 建置

需要 .NET SDK 與已安裝 Rhino 8；此專案直接引用本機官方 SDK，不另外下載 RhinoCommon 套件。

```sh
dotnet build src/CabinetFlow.csproj -c Release -p:NuGetAudit=false
dotnet run --project tests/PlannerTests.csproj -c Release
```

外掛目標是 `net7.0`，可由 Rhino 8 的 .NET 7／8 執行。純模型測試專案使用本機 .NET 10 SDK。Windows 自動使用 `Program Files/Rhino 8/System`；自訂安裝路徑可傳 `-p:RhinoPath=...`。

技術基礎：[RhinoCommon 官方說明](https://developer.rhino3d.com/guides/rhinocommon/what-is-rhinocommon/)與 [Rhino .NET 官方說明](https://developer.rhino3d.com/guides/rhinocommon/moving-to-dotnet-core/)。

## 後續整合方向

把任意櫃格拆分規則與視覺選格加入 Planner；用標準零件庫取代簡化五金；加入真實 UV、封邊與加工資料。既有 `CabinetSpec`、`CellOptions`、`Part` 是獨立參數層，可供未來 VisualARQ／Grasshopper adapter 使用。
