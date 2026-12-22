# KeyRest · Windows Keyboard Locker

**Lock the keyboard. Keep the mouse working.** Click a tray icon to clean your laptop keyboard, put a book over the keys, or let your cat walk across your desk without typing into an open window.

[**Download KeyRest.exe**](https://github.com/M0ntanus/KeyRest/releases/latest/download/KeyRest.exe) · [Release notes & checksums](https://github.com/M0ntanus/KeyRest/releases/latest) · [简体中文说明](README.zh-CN.md)

![KeyRest tray menu showing the mint unlocked icon and coral locked icon](docs/en.png)

*Left — standard Windows mode. Right — locked with the optional ASUS integration. The gray switch is off, the mint switch is on. The switch controls startup independently of the lock.*

## Start in three clicks

1. Download and run **KeyRest.exe**. Look near the clock or expand the hidden icons with **∧**.
2. Click the **mint open padlock**. It turns **red and closed**. Keep scrolling, clicking and watching videos with your mouse.
3. Lift anything resting on the keys, then click the **red padlock** to type again.

Right-click the tray icon and click **Start at sign-in** to turn it on or off. The menu stays open so you can see the result. This does not change the current lock state. There's no timer, password or unlock shortcut to remember. KeyRest starts unlocked and follows your Windows display language (Chinese or English).

> **Try it first in a blank text editor.** This is an accidental-input guard. Keep a working mouse available, avoid the power button and use Windows session locking when leaving your computer unattended.

## Extra hotkeys in v1.1

Start normally first. If a media or airplane-mode key still works, **quit KeyRest** from the tray, then right-click the trusted EXE and choose **Run as administrator**. This optional mode temporarily disables matching HID collections system-wide while locked. The ordinary version does not request elevation. Review the source before elevating an unsigned executable.

| Input route | Coverage |
| --- | --- |
| Standard keyboard | The keyboard hook covers ordinary, extended and Windows system key messages, including function keys. Built-in and external keyboards lock together. |
| Media and volume | Standard media keys are filtered normally. Elevated mode also looks for a separate consumer-control collection on the same HID interface as a keyboard. Other shortcuts on that collection may pause too. |
| Manufacturer shortcuts | The [optional ASUS / ROG bridge](ASUS/README.md) filters selected M and Fn actions in G-Helper. Unknown vendor collections stay enabled. [Adapter notes](docs/compatibility.md) explain how other utilities can read the same signal. |
| Airplane mode | Elevated mode looks for a dedicated flight-switch collection on a keyboard interface, regardless of the key label or manufacturer. It never changes the configured Wi-Fi or Bluetooth state. |
| System controls | Windows key events and known bridged actions are filtered. The entire power-control collection stays enabled. Firmware sleep, the power button, Ctrl+Alt+Delete, secure desktops and raw input can bypass KeyRest. |

Hover over the red padlock. **Flight** and **Media** mean at least one matching collection was confirmed disabled at lock time. **No match** means none qualified. **?** means incomplete protection. Re-lock after plugging in a different keyboard. Mouse buttons, movement and wheel stay available. Keyboard macros on a mouse may be filtered.

An elevated helper runs only for the lock and attempts to restore the devices it changed on unlock, exit or loss of the parent process. KeyRest also unlocks on Windows session lock, disconnect or suspend notifications. If both processes are forcibly terminated or a device fails to return, restart Windows. The change does not persist across reboot. Do not rely on KeyRest for security.

**Windows hotkeys** is the default. **ASUS hotkeys connected** requires a compatible patched G-Helper. Stock G-Helper and Armoury Crate alone do not enable the bridge. No drivers, network adapters, touchpads, whole keyboards or mouse devices are disabled. Hardware testing is limited to a ROG Strix G16 G614FR. [Test scope and known limits](docs/compatibility.md).

## Installation & troubleshooting

- **Requirements** — Windows 10 or 11 desktop with .NET Framework 4.8. The core is a portable AnyCPU executable. Development machine: Windows 11 x64, ROG Strix G16 G614FR. Other devices need field reports.
- **Start at sign-in** — keep the EXE in a permanent folder. The switch is off for a fresh installation. It recognizes existing plain shortcuts to this EXE in your Windows Startup folder, even if renamed. Turning it off removes those shortcuts. It leaves other apps, shortcuts with arguments and scheduled tasks alone.
- **Permissions** — Windows starts KeyRest unlocked in normal mode for the current user. This does not grant administrator rights. If Windows has disabled a shortcut, re-enable it under Settings → Apps → Startup. Turn startup off before moving the EXE and back on at its new location.
- **Missing tray icon?** Check the hidden icons. To recover from a frozen tray, use the mouse to end KeyRest in Task Manager. End the tray process first so its helper can restore devices.
- **Windows warns about the publisher?** This release is unsigned. Review the source or build locally. Compare `Get-FileHash .\KeyRest.exe -Algorithm SHA256` against the release checksum to verify the download.
- **Remove** — turn off **Start at sign-in**, quit KeyRest, then delete the EXE.

## How it works

[KeyboardLock.cs](KeyboardLock.cs) installs a Windows low-level keyboard hook on a dedicated thread only while locked. A key already held at lock time is allowed one release to avoid stuck modifiers. The core keeps no typing history, writes no keystroke logs and makes no network requests. The optional bridge shares lock state through a session-local event.

## Build & contribute

From a Windows PowerShell terminal in the repository root, run `.\Build.ps1`. The script uses the .NET Framework C# compiler, runs the English and Chinese checks, then produces `KeyRest.exe`. Tests use a pass-through hook and isolated event names. They check key filtering separately and do not lock your keyboard.

[Report a hotkey or share a tested model](https://github.com/M0ntanus/KeyRest/issues/new/choose). Include the laptop model, Windows version, tray mode and the exact key that still responds. A star helps other Windows users discover KeyRest if it solved your problem.

## License

The standalone core is [MIT licensed](LICENSE). The optional [G-Helper](https://github.com/seerge/g-helper) patch in [ASUS](ASUS/) is distributed separately under [GPLv3](ASUS/LICENSE). KeyRest is independent of ASUS and the upstream G-Helper project.
