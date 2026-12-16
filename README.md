# CFStudio 0.16.2

CFStudio 是 Rhino 的系統櫃設計外掛。這是 **測試用版本**，請使用副本試作。圖面、五金淨空、裁切與用料需依現場和廠商規格確認。

![Rhino 9 內的 CFStudio 操作示範](docs/cfstudio-demo.gif)

這段 30 秒操作示範由 AI 規劃、操作 Rhino 9 錄製並剪輯。內容包含衣櫃、書櫃、廚房上下櫃及冰箱預留位，並示範生成後再編輯、2D 平面切換與吊櫃虛線。

## 拖放安裝（免用終端機）

1. 下載對應的安裝檔。[macOS YAK](https://github.com/ZionW/CabinetFlow/releases/download/v0.16.2/cfstudio-0.16.2-rh8_38-mac.yak) · [Windows YAK](https://github.com/ZionW/CabinetFlow/releases/download/v0.16.2/cfstudio-0.16.2-rh8_38-win.yak)
2. 開啟 Rhino，把下載的 `.yak` 從 Finder 或檔案總管拖到 Rhino 的**模型視窗**。依 Rhino 的提示完成安裝。[McNeel 拖放安裝說明](https://discourse.mcneel.com/t/rhino-for-mac-drag-drop-install-for-yak-files/164505/5)
3. 重新開啟 Rhino，在 Rhino 視窗內的指令欄輸入 `CFStudio`。面板上方可切換語言及開啟「操作說明」。

套件標記為 Rhino 8.38 以上。Windows 請使用 .NET Core 模式。Windows 套件已封裝並檢查內容，尚未在 Windows Rhino 實機驗證。

[完整操作說明](Studio.md)
