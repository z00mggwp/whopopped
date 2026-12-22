# Contributing

Build with `build.ps1 -Tests` and run `build\tests.exe`, then `build\tests.exe --live` without touching the mouse. The compiler of Windows knows C# 5, so no `$"..."` and no `?.`.

- `src/Judge.cs` decides whether you asked for a window. It does not call Windows, so every rule can be tested with made-up times.
- `src/Watch.cs` listens to Windows, `src/Native.cs` asks about processes, `src/Tasks.cs` searches the planned tasks.

If a window is missing in the list or should not be there, open an issue and tell what you did in the second before.
