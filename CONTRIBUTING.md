# Contributing to folder-from-selection

The goal: **one right-click to tidy files into a folder, and never lose or replace a file.**

- Logic goes in `FolderFromSelection.Core` (no Windows calls) with a test: `FolderNamer` (suggestion and name checks), `MovePlan` (what moves, what is skipped and why, undo), `Gathered`, `ShellMenu`.
- `src/FolderFromSelection` holds only the Windows parts: the named pipe that gathers items, the moves, the window, the tray Undo, the registry keys.
- Moves must never overwrite. Any new kind of move needs an undo and a test.
- The program writes only the two menu keys under `HKCU\Software\Classes`. Anything new it writes must also be removed by `--uninstall`.

Before a pull request:

```
dotnet test
dotnet build -c Release
```

Say whether you tried it on real Windows, which build, and how many items you selected.
