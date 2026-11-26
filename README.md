# Peely

English · [繁體中文](README.zh-TW.md) · [简体中文](README.zh-CN.md)

Double-click a blank spot on your Windows desktop, write something down, and press Enter. When you're done with a note, peel it off the desktop by its corner.

![Light and dark Peely notes on the Windows desktop with the theme menu open](docs/images/desktop.png)

## Download

[Get Peely for Windows 11 x64](https://github.com/RyuuMeow/Peely/releases/latest). Both editions include the .NET runtime.

| Edition | How to use it | Where your notes live |
| --- | --- | --- |
| Installer | Run the Setup EXE, then open Peely from Start. It installs for your Windows account. | `%LOCALAPPDATA%\Peely` |
| Portable | Extract the entire ZIP to a writable folder and run `Peely.exe`. | The `Data` folder beside `Peely.exe` |

Quit Peely from the system tray before switching editions. To move your notes, quit the app and copy the contents of its data folder to the new location. When updating the portable edition, keep your `Data` folder.

## On the desktop

| Action | Gesture |
| --- | --- |
| Create or edit | Double-click empty desktop space to create a note at the pointer, or double-click a note to edit it. |
| Finish writing | Press **Enter** or click outside the note. **Shift+Enter** adds a line break. |
| Move | Drag the top strip. Its handle appears on hover. |
| Archive | Pull up from either bottom corner. Let go partway to stick the note back down. Once the top edge comes free, release to slide it away. You can also choose **Archive** from the note menu. |
| Restore | Open **Archive** in the tray menu and select one of the ten most recent notes. **Open archive file** opens the full Markdown history. |

| Create | Peel to archive |
| --- | --- |
| ![A new note centered at the desktop double-click](docs/images/create.png) | ![Lifting a bottom corner to archive a note](docs/images/archive.png) |

## Make it yours

Choose from eight paper-and-ink pairs. Right-click a note to change its theme, or choose **Use default theme** to follow the tray setting. **Text size → Auto** fits the text as you type, down to a minimum readable size. The note stops accepting more text when it is full.

![Peely system tray menu](docs/images/tray.png)

Choose **Default theme → Edit themes** to open `themes.toml`. Each theme inherits the font, dimensions, padding and colors from `[defaults]`. Save the file to update open notes. The tray also has **Always on top** and **Start with Windows**.

## Build

On Windows with the .NET 10 SDK, run the app or the background checks from the repository root.

```powershell
dotnet run --project Peely.csproj
dotnet run --project Tests/Peely.Tests.csproj -c Release
```

To package both editions, install Inno Setup 6 and run `./packaging/Release.ps1` in PowerShell 7. It writes the installer, portable ZIP and SHA-256 checksums under `dist/v<version>/`.

## License

Peely's source code is available under the [MIT license](LICENSE). The menu uses [Phosphor icons](Assets/Phosphor/LICENSE.txt), and TOML parsing uses [Tomlyn](licenses/Tomlyn.txt).
