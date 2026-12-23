> **Note:** This project is no longer actively developed. The code and releases stay available.

# whopopped

You are typing or playing, and suddenly another window is in front. Or a black window flashes for a moment and is gone before you can read it. `whopopped` writes down which program it was and who started it.

![whopopped shows a line of time and that a planned task named Backup flashed three times](docs/window.png)

(The programs in the picture are made up.)

With [Scoop](https://scoop.sh):

```
scoop bucket add z00 https://github.com/z00mggwp/scoop-bucket
scoop install z00/whopopped
```

## Use

Download `whopopped.exe` from [Releases](https://github.com/z00mggwp/whopopped/releases) and start it. It sits next to the clock and watches. After a window has bothered you, click the icon: the newest is on top, and a click on it shows where it comes from. It needs Windows 10 or 11, no installation and no administrator.

For every window you see the program, its full command, what started it, and where you were. If a planned task is behind it, you also get the name of the task. That is the most common reason for a black window that flashes.

## How it decides

A window is listed only if it came without you. These are left out:

- windows right after a click, Enter, Tab, Alt, Ctrl or the Windows key, and programs you have just started
- windows of the program you are in
- the window that comes to the front because you closed the one before

So a window that steals the focus exactly while you click is missed.

## What it does not do

- It does not record what you type. It only asks Windows whether the keys named above and the mouse buttons are down.
- It saves nothing and sends nothing. The list is gone when you quit. Commands can contain private things, so read them before you post them.
- It does not block windows, it only tells you whose they are.
- Windows 11 shows black windows inside Windows Terminal. whopopped then looks for the console program that was started just before. If that is gone already, you only see the terminal.
- For programs that run as administrator, Windows does not always tell the command. Start whopopped as administrator to see it.

## Build

```
powershell -ExecutionPolicy Bypass -File build.ps1 -Tests
build\tests.exe
```

The compiler is part of Windows. `build\tests.exe --live` opens real windows for some seconds and checks that the right ones are noticed.

MIT
