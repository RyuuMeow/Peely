# Peely

[English](README.md) · 繁體中文 · [简体中文](README.zh-CN.md)

在 Windows 桌面空白處點兩下，就能寫一張便條。按 Enter 收筆，用完時抓住紙角，把它從桌面撕下來。

![桌面上的深淺色便條與單張主題選單](docs/images/desktop.png)

## 下載

[下載 Windows 11 x64 版 Peely](https://github.com/RyuuMeow/Peely/releases/latest)。兩個版本都內含 .NET 執行環境。

| 版本 | 使用方式 | 資料位置 |
| --- | --- | --- |
| 安裝版 | 執行 Setup EXE 安裝到目前使用者帳戶，再從開始功能表開啟 Peely。 | `%LOCALAPPDATA%\Peely` |
| 免安裝版 | 將整個 ZIP 解壓縮到可寫入的資料夾，再執行 `Peely.exe`。 | `Peely.exe` 旁的 `Data` 資料夾 |

切換版本前，先從系統匣結束 Peely。要搬移便條，請在程式關閉時把資料夾內容複製到新版本的資料位置。更新免安裝版時保留原本的 `Data` 資料夾。

## 桌面操作

| 動作 | 操作方式 |
| --- | --- |
| 新增或編輯 | 在桌面空白處點兩下，以滑鼠位置為中心貼上新紙。點兩下既有便條即可編輯。 |
| 完成輸入 | 按 **Enter** 或點擊紙外。**Shift+Enter** 換行。 |
| 移動 | 拖曳頂部色帶。滑鼠移上去時會出現握柄。 |
| 封存 | 從左下角或右下角往上拉。半途放開，紙會貼回原位；等頂邊完全撕開，放手就會滑出桌面。也能從便條右鍵選單選 **Archive**。 |
| 貼回便條 | 在系統匣的 **Archive** 選取最近十張中的一張。**Open archive file** 可開啟完整的 Markdown 封存紀錄。 |

| 新增便條 | 撕角封存 |
| --- | --- |
| ![在滑鼠位置新增便條](docs/images/create.png) | ![從下方紙角撕起便條](docs/images/archive.png) |

## 主題與設定

內建八組紙色與字色。右鍵可替單張便條換主題，選 **Use default theme** 就會跟隨全域設定。使用 **Text size → Auto** 時，字會隨內容增加而縮小；到達最小字級且紙已寫滿，就會停止接受更多文字。

![Peely 的系統匣選單](docs/images/tray.png)

從 **Default theme → Edit themes** 開啟 `themes.toml`。每個主題都能繼承或覆寫 `[defaults]` 的字型、尺寸、內距與配色，存檔後便條會即時更新。系統匣也能切換 **Always on top**（置頂）和 **Start with Windows**（登入時啟動）。

## 建置

在 Windows 安裝 .NET 10 SDK 後，可從專案根目錄執行程式或背景檢查。

```powershell
dotnet run --project Peely.csproj
dotnet run --project Tests/Peely.Tests.csproj -c Release
```

若要打包兩種版本，請安裝 Inno Setup 6，再以 PowerShell 7 執行 `./packaging/Release.ps1`。安裝程式、免安裝 ZIP 與 SHA-256 校驗檔會寫入 `dist/v<版本>/`。

## 授權

Peely 原始碼採 [MIT 授權](LICENSE)。選單使用 [Phosphor 圖示](Assets/Phosphor/LICENSE.txt)，TOML 解析使用 [Tomlyn](licenses/Tomlyn.txt)。
