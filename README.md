# KeyRest · Windows Keyboard Locker

**Lock the keyboard. Keep the mouse working.** Click a tray icon to clean your laptop keyboard, put a book over the keys, or let your cat walk across your desk without typing into an open window.

[**Download KeyRest.exe**](https://github.com/M0ntanus/KeyRest/releases/latest/download/KeyRest.exe) · [Release notes & checksums](https://github.com/M0ntanus/KeyRest/releases/latest) · [简体中文说明](README.zh-CN.md)

![KeyRest tray menu showing the mint unlocked icon and coral locked icon](docs/en.png)

*Left — standard Windows mode. Right — locked with the optional ASUS integration. Both modes use the same two icons.*

## Start in three clicks

1. Download and run **KeyRest.exe**. Look near the clock or expand the hidden icons with **∧**.
2. Click the **mint open padlock**. It turns **red and closed**. Keep scrolling, clicking and watching videos with your mouse.
3. Lift anything resting on the keys, then click the **red padlock** to type again.

Right-click the icon to check the mode or choose **Unlock and quit**. There's no timer, password or unlock shortcut to remember. KeyRest starts unlocked and follows your Windows display language (Chinese or English).

> **Try it first in a blank text editor.** This is an accidental-input guard. Keep a working mouse available, avoid the power button and use Windows session locking when leaving your computer unattended.

## What gets blocked?

| Input | Behavior while locked |
| --- | --- |
| Built-in, USB and Bluetooth keyboards | Ordinary key presses and releases delivered through Windows are filtered together. You cannot exempt an external keyboard. |
| Volume, media, browser and function keys | Covered when Windows delivers them as keyboard events. Laptop firmware and vendor utilities can take other routes. |
| Mouse clicks, pointer and wheel | Stay available. A mouse macro that emulates typing can be blocked. |
| ASUS / ROG M keys and Fn shortcuts | The [optional G-Helper patch](ASUS/README.md) filters selected events including mic mute and keyboard backlight on compatible models. |
| Power button, Ctrl+Alt+Delete, secure desktops or raw input | Outside the guaranteed coverage. Some games and elevated apps may still respond. |

**Windows hotkeys** is the normal mode on any brand. **ASUS hotkeys connected** appears when a compatible patched G-Helper signals readiness. Standard G-Helper and Armoury Crate alone do not enable this integration. KeyRest does not install a driver or replace your laptop software.

## Installation & troubleshooting

- **Requirements** — Windows 10 or 11 desktop with .NET Framework 4.x. The core is a portable AnyCPU executable. Development machine: Windows 11 x64, ROG Strix G16 G614FR. Other devices need field reports.
- **Start at login** — optionally keep the EXE in a permanent folder and place a shortcut in `shell:startup`. The download makes no startup changes.
- **Missing tray icon?** Check the hidden icons. To recover from a frozen tray, use the mouse to end KeyRest in Task Manager. Closing the process releases its keyboard hook.
- **Windows warns about the publisher?** This release is unsigned. Review the source or build locally. Compare `Get-FileHash .\KeyRest.exe -Algorithm SHA256` against the release checksum to verify the download.
- **Remove** — quit KeyRest, remove any startup shortcut you added, then delete the EXE.

## How it works

[KeyboardLock.cs](KeyboardLock.cs) installs a Windows low-level keyboard hook on a dedicated thread only while locked. A key already held at lock time is allowed one release to avoid stuck modifiers. The core keeps no typing history, writes no keystroke logs and makes no network requests. The optional bridge shares lock state through a session-local event.

## Build & contribute

From a Windows PowerShell terminal in the repository root, run `.\Build.ps1`. The script uses the .NET Framework C# compiler, runs the English and Chinese checks, then produces `KeyRest.exe`. Tests use a pass-through hook and isolated event names. They check key filtering separately and do not lock your keyboard.

[Report a hotkey or share a tested model](https://github.com/M0ntanus/KeyRest/issues/new/choose). Include the laptop model, Windows version, tray mode and the exact key that still responds. A star helps other Windows users discover KeyRest if it solved your problem.

## License

The standalone core is [MIT licensed](LICENSE). The optional [G-Helper](https://github.com/seerge/g-helper) patch in [ASUS](ASUS/) is distributed separately under [GPLv3](ASUS/LICENSE). KeyRest is independent of ASUS and the upstream G-Helper project.
