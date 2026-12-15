# CFStudio 0.16.2

CFStudio 是 Rhino 的系統櫃設計外掛。這是 **測試用版本**，請使用副本試作。圖面、五金淨空、裁切與用料需依現場和廠商規格確認。

![Rhino 9 內的 CFStudio 操作示範](docs/cfstudio-demo.gif)

這段 30 秒操作示範由 AI 規劃、操作 Rhino 9 錄製並剪輯。內容包含衣櫃、書櫃、廚房上下櫃及冰箱預留位，並示範生成後再編輯、2D 平面切換與吊櫃虛線。

## 安裝與使用

1. 從 [GitHub Releases](https://github.com/ZionW/CabinetFlow/releases) 下載 YAK。依作業系統選擇 `-mac.yak` 或 `-win.yak`。安裝後重新開啟 Rhino。Windows 請以 .NET Core 模式執行 Rhino。
2. 執行 `CFStudio`。面板上方可切換繁體中文、English、日本語和한국어，並開啟「操作說明」。
3. 執行 `CFStudioEdit` 修改既有櫃體，或用 `CFStudioRun` 規劃並排及 L 型櫃體。

macOS 終端機（將路徑換成下載位置）

```sh
"/Applications/Rhino 9.app/Contents/Resources/bin/yak" install "$HOME/Downloads/cfstudio-0.16.2-rh8_38-mac.yak"
```

Windows PowerShell（將路徑換成下載位置）

```powershell
& "$env:ProgramFiles\Rhino 9\System\Yak.exe" install "$env:USERPROFILE\Downloads\cfstudio-0.16.2-rh8_38-win.yak"
```

套件標記為 Rhino 8.38 以上。macOS 已用 Rhino 9 驗證。Windows 版已封裝並檢查內容，尚未在 Windows Rhino 實機安裝驗證。

[完整操作說明](Studio.md) · [McNeel Yak 安裝指令](https://developer.rhino3d.com/en/guides/yak/yak-cli-reference/#install)
