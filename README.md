# folder-from-selection

**Put selected files into a new folder in one step.** Select files or folders in Explorer, right-click, pick **New folder with selection**, check the suggested name, press Enter. The folder is made next to them and everything selected is moved in. Changed your mind? **Undo** puts it all back for a minute afterwards.

This answers [PowerToys issue #3569](https://github.com/microsoft/PowerToys/issues/3569) ("New folder with selection", as macOS Finder has), open since 2020.

## Download

Get `folder-from-selection-windows.zip` from the [latest release](https://github.com/abokhatwamoazz3-sketch/folder-from-selection/releases/latest) and unzip it somewhere it can stay (the menu runs the program from there). Double-click `Add-Right-Click-Menu.bat` once. Nothing to install: .NET is built into the .exe. `Remove-Right-Click-Menu.bat` takes the menu entry off again, and `Start.bat` shows the help.

On Windows 11 the entry is under **Show more options** (or hold Shift while right-clicking).

## The suggested name

It takes the start the names share, cut back to a whole word:

| Selected | Suggested folder |
|---|---|
| `IMG_2024_01.jpg`, `IMG_2024_02.jpg`, `IMG_2024_10.jpg` | `IMG_2024` |
| `Report final v1.docx`, `Report final v2.docx` | `Report final` |
| `Invoice - March.pdf`, `Invoice - April.pdf` | `Invoice` |
| `holiday (1).jpg`, `holiday (2).jpg` | `holiday` |
| `a.txt`, `b.txt` | `New folder` |

If that name is taken, it suggests `name (2)`. You can type any name instead.

## Safe by design

- **Nothing is ever replaced.** An item whose name is already in the new folder stays where it is, and the window lists it with the reason. So does a file that is open in another program.
- **Undo for 60 seconds** moves everything back and removes the new folder if it is then empty. If you close the window early, Undo stays in a tray icon until the minute is over.
- It only moves within the same folder you selected from, so nothing is copied and it is instant even for large files.

## How it handles many selected items

Explorer starts the program once for every selected item. The first copy opens the window and the others hand their item to it through a private pipe (only your user can connect) and exit, so you get one window with everything in it. With many items the list can take a second or two to fill; the count updates as they arrive. Windows shows this kind of menu entry for up to 100 selected items ([Microsoft: verb selection model](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-employ-the-verb-selection-model)); for more, the entry does not appear.

## Limits

- **Not tried on real Windows yet.** The naming, the move plan and the undo plan are tested, and GitHub Actions builds it on Windows, but nobody has right-clicked it on a real PC. Please [open an issue](../../issues) with what happens.
- Up to 100 items per right-click (Windows' limit, see above).
- The right-click menu writes two keys under `HKEY_CURRENT_USER\Software\Classes` (your user only, no administrator rights). Nothing else is written.

## Build

```
dotnet test
dotnet publish src/FolderFromSelection/FolderFromSelection.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Project layout

```
src/FolderFromSelection.Core/   no Windows calls: name suggestion, name checks, move plan, undo plan, gathered paths, menu keys
src/FolderFromSelection/        the Windows app: gathering through a named pipe, moving, the window, the tray Undo, registry
tests/                          xUnit tests for Core
```

## License

MIT. See [LICENSE](LICENSE).
