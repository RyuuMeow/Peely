# Peely

[English](README.md) · [繁體中文](README.zh-TW.md) · 简体中文

双击 Windows 桌面的空白处，就能写一张便笺。按 Enter 结束输入，用完后捏住纸角，把它从桌面上撕下来。

![桌面上的深浅色便笺和单张便笺的主题菜单](docs/images/desktop.png)

## 下载

[下载适用于 Windows 11 x64 的 Peely](https://github.com/RyuuMeow/Peely/releases/latest)。两个版本都自带 .NET 运行时。

| 版本 | 使用方式 | 数据位置 |
| --- | --- | --- |
| 安装版 | 运行 Setup EXE，为当前 Windows 用户安装，再从开始菜单打开 Peely。 | `%LOCALAPPDATA%\Peely` |
| 便携版 | 将整个 ZIP 解压到可写入的文件夹，再运行 `Peely.exe`。 | `Peely.exe` 旁边的 `Data` 文件夹 |

切换版本前，请先从系统托盘退出 Peely。要迁移便笺，请在程序关闭时，把数据文件夹中的内容复制到新位置。更新便携版时请保留原有的 `Data` 文件夹。

## 桌面操作

| 操作 | 使用方法 |
| --- | --- |
| 新建或编辑 | 双击桌面空白处，在鼠标位置贴一张新便笺。双击已有的便笺即可编辑。 |
| 结束输入 | 按 **Enter** 或点击便笺外部。**Shift+Enter** 换行。 |
| 移动 | 拖动顶部色带。鼠标移上去时会显示拖动手柄。 |
| 归档 | 从任意一个下角向上拉。中途松手，便笺会贴回原处；等顶边完全揭开，松手就会滑出桌面。也可以在便笺的右键菜单中选择 **Archive**。 |
| 恢复便笺 | 在托盘的 **Archive** 菜单中选择最近十张中的一张。**Open archive file** 可打开完整的 Markdown 归档记录。 |

| 新建便笺 | 撕角归档 |
| --- | --- |
| ![在鼠标位置新建便笺](docs/images/create.png) | ![从底部纸角揭起便笺](docs/images/archive.png) |

## 主题与设置

内置八组纸张和文字配色。右键可为单张便笺切换主题，选择 **Use default theme** 即可跟随全局设置。使用 **Text size → Auto** 时，文字会随内容增加而缩小；达到最小字号且便笺已满，就会停止接受更多文字。

![Peely 系统托盘菜单](docs/images/tray.png)

通过 **Default theme → Edit themes** 打开 `themes.toml`。每个主题都能继承或覆盖 `[defaults]` 中的字体、尺寸、内边距和配色，保存后便笺会立即更新。托盘中还可以切换 **Always on top**（置顶）和 **Start with Windows**（登录时启动）。

## 构建

在 Windows 上安装 .NET 10 SDK 后，可在项目根目录运行程序或后台检查。

```powershell
dotnet run --project Peely.csproj
dotnet run --project Tests/Peely.Tests.csproj -c Release
```

要打包两个版本，请安装 Inno Setup 6，再通过 PowerShell 7 运行 `./packaging/Release.ps1`。安装程序、便携版 ZIP 和 SHA-256 校验文件将写入 `dist/v<版本>/`。

## 许可证

Peely 源代码按 [MIT 许可证](LICENSE)发布。菜单采用 [Phosphor 图标](Assets/Phosphor/LICENSE.txt)，TOML 解析使用 [Tomlyn](licenses/Tomlyn.txt)。
