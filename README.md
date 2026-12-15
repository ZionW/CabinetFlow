# CFStudio 0.16

CFStudio 是 Rhino 的系統櫃設計外掛。這是 **測試用版本**，請使用副本試作。圖面、五金淨空、裁切與用料需依現場和廠商規格確認。

![Rhino 9 內的 CFStudio 操作示範](docs/cfstudio-demo.gif)

GIF 使用 0.15 版錄製，展示櫃型、層板、插座、門片及 2D 平面切換。

## 安裝與使用

1. 從 [GitHub Releases](https://github.com/ZionW/CabinetFlow/releases) 下載 YAK。在 macOS 終端機用下方指令安裝本機 YAK，再重新開啟 Rhino。
2. 執行 `CFStudio`。面板上方可切換繁體中文、English、日本語和한국어，並開啟「操作說明」。
3. 執行 `CFStudioEdit` 修改既有櫃體，或用 `CFStudioRun` 規劃並排及 L 型櫃體。

macOS 終端機（將路徑換成下載位置）

```sh
"/Applications/Rhino 9.app/Contents/Resources/bin/yak" install "$HOME/Downloads/cfstudio-0.16.0-rh8_38-mac.yak"
```

[完整操作說明](Studio.md) · [McNeel Yak 安裝指令](https://developer.rhino3d.com/en/guides/yak/yak-cli-reference/#install)
