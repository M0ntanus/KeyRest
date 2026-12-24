# KeyRest · Windows Keyboard Locker

**Lock the keyboard. Keep the mouse working.** Click a tray icon to clean your laptop keyboard, put a book over the keys, or let your cat walk across your desk without typing into an open window.

[**Download KeyRest.exe**](https://github.com/M0ntanus/KeyRest/releases/latest/download/KeyRest.exe) · [Release notes & checksums](https://github.com/M0ntanus/KeyRest/releases/latest) · [简体中文说明](README.zh-CN.md)

**[v1.4.0](https://github.com/M0ntanus/KeyRest/releases/tag/v1.4.0) is the recommended stable release.** Feature development on the portable app is paused. The download runs without a kernel driver.

![KeyRest tray menu showing the mint unlocked icon and coral locked icon](docs/en.png)

*Left shows an unlocked keyboard. Right shows the active system filter. The separate switch controls startup. Gray means off, mint means on.*

## Quick start

1. Download and run **KeyRest.exe**. Look near the clock or expand the hidden icons with **∧**.
2. Click the **mint open padlock**. It turns **red and closed**. Keep scrolling, clicking and watching videos with your mouse.
3. Lift anything resting on the keys, then click the **red padlock** to type again.

Right-click the tray icon and click **Start at sign-in** to turn it on or off. The menu stays open so you can see the result. This does not change the current lock state. There's no cleaning countdown, password or unlock shortcut to remember. KeyRest starts unlocked and follows your Windows display language (Chinese or English).

> **Try it first in a blank text editor.** This is an accidental-input guard. Keep a working mouse available, avoid the power button and use Windows session locking when leaving your computer unattended.

## Recovery in v1.4

**Locking has no fixed time limit.** A responsive tray keeps the keyboard locked. If the tray stops responding for about six seconds after lock, the input thread releases its hook and the recovery helper attempts to restore Windows settings and any devices it paused. The icon can lag behind until Explorer and the tray respond again. If an interruption occurs, remove anything on the keyboard and check the lock before continuing.

One portable EXE handles normal startup and recovery. The release includes no kernel driver, background service or updater.

## System shortcuts

A single click applies Windows filtering across the keyboard. This helps prevent accidental shortcuts such as Win + G without a shortcut list or administrator rights. Right-click the red padlock to check the active protection.

- **System filter** — Windows ignores short presses. The keyboard hook stays active throughout the lock. The Windows [20-second limit](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-filterkeys) applies to each press. **The lock does not expire after 20 seconds.** A key held beyond that interval could still trigger a system action that bypasses hooks.
- **Basic blocking** — KeyRest keeps the hook running if Filter Keys is already enabled, Windows declines the change or the recovery helper cannot start. Existing accessibility settings are preserved. Some system shortcuts may still work.

On one Windows 11 ROG laptop, pressing physical Win + G did not open Xbox Game Bar with the filter active and worked again after unlock. HDR and recording shortcuts were not individually tested. KeyRest leaves the Game Bar app installed and makes no permanent hotkey changes.

## Additional hardware keys

Start normally first. If a media or airplane-mode key still works, **quit KeyRest** from the tray, then right-click the trusted EXE and choose **Run as administrator**. This optional mode temporarily disables matching HID collections system-wide while locked. The ordinary version does not request elevation. Review the source before elevating an unsigned executable.

| Input route | Coverage |
| --- | --- |
| Standard keyboard | The keyboard hook covers ordinary, extended and Windows system key messages, including function keys. Built-in and external keyboards lock together. |
| Media and volume | Standard media keys are filtered normally. Elevated mode also looks for a separate consumer-control collection on the same HID interface as a keyboard. Other shortcuts on that collection may pause too. |
| Manufacturer shortcuts | The [optional ASUS / ROG bridge](ASUS/README.md) filters selected M and Fn actions in G-Helper. Unknown vendor collections stay enabled. [Adapter notes](docs/compatibility.md) explain how other utilities can read the same signal. |
| Airplane mode | Elevated mode looks for a dedicated flight-switch collection on a keyboard interface, regardless of the key label or manufacturer. It never changes the configured Wi-Fi or Bluetooth state. |
| System controls | Windows key events and known bridged actions are filtered. The entire power-control collection stays enabled. Firmware sleep, the power button, Ctrl+Alt+Delete, secure desktops and raw input can bypass KeyRest. |

Hover over the red padlock. **Flight** and **Media** mean at least one matching collection was confirmed disabled at lock time. **No match** means none qualified. **?** means incomplete protection. Re-lock after plugging in a different keyboard. Mouse buttons, movement and wheel stay available. Keyboard macros on a mouse may be filtered.

The temporary helper runs while filtering or managing extra devices. Unlocking, quitting, a lost tray process, Windows session lock, disconnect or suspend triggers recovery. Do not rely on KeyRest for security.

Hover over the padlock for optional hardware details. **ASUS** requires a compatible patched G-Helper. Stock G-Helper and Armoury Crate alone do not enable the bridge. No drivers, network adapters, touchpads, whole keyboards or mouse devices are disabled. Hardware testing is limited to a ROG Strix G16 G614FR. [Test scope and known limits](docs/compatibility.md).

## Installation & troubleshooting

- **Requirements** — Windows 10 or 11 desktop with .NET Framework 4.8. The core is a portable AnyCPU executable. Development machine: Windows 11 x64, ROG Strix G16 G614FR. Other devices need field reports.
- **Start at sign-in** — keep the EXE in a permanent folder. The switch is off for a fresh installation. It recognizes existing plain shortcuts to this EXE in your Windows Startup folder, even if renamed. Turning it off removes those shortcuts. It leaves other apps, shortcuts with arguments and scheduled tasks alone.
- **Permissions** — Windows starts KeyRest unlocked in normal mode for the current user. This does not grant administrator rights. If Windows has disabled a shortcut, re-enable it under Settings → Apps → Startup. Turn startup off before moving the EXE and back on at its new location.
- **Missing tray icon?** Check the hidden icons. To recover from a frozen tray, use the mouse to end KeyRest in Task Manager. End the tray process first so its helper can restore devices.
- **Slow typing after a forced shutdown?** If both processes were killed, use the mouse to check Settings → Accessibility → Keyboard → Filter Keys. Turn it off if it was originally off. Restart Windows if hotkeys are still affected.
- **Windows warns about the publisher?** This release is unsigned. Review the source or build locally. Compare `Get-FileHash .\KeyRest.exe -Algorithm SHA256` against the release checksum to verify the download.
- **Remove** — turn off **Start at sign-in**, quit KeyRest, then delete the EXE.

## How it works

[InputFilter.cs](InputFilter.cs) temporarily sets the Windows SlowKeys acceptance delay for the current desktop. It does not write to the saved user profile. If you or another program changes the settings while locked, KeyRest leaves the new settings in place.

[KeyboardLock.cs](KeyboardLock.cs) installs a Windows low-level keyboard hook on a dedicated thread only while locked. A key already held at lock time is allowed one release to avoid stuck modifiers. The core keeps no typing history, writes no keystroke logs and makes no network requests. The optional bridge shares lock state through a session-local event.

## Keyboard driver experiment

The separate [keyboard filter experiment](https://github.com/M0ntanus/KeyRest/tree/experiment/keyboard-class-filter) explores filtering input in the Windows keyboard driver stack. It branched from v1.3.0 and is available as source for review and simulation only. The driver is unsigned and has not been tested on hardware. For everyday use, stay on v1.4.0.

## Build & contribute

From a Windows PowerShell terminal in the repository root, run `.\Build.ps1`. The script uses the .NET Framework C# compiler, runs the English and Chinese checks, then produces `KeyRest.exe`. Tests use a pass-through hook, isolated event names and simulated accessibility settings. They cover keyboard messages, a virtual 24-hour lock, loss of the tray and safe restoration without blocking your input.

[Report a hotkey or share a tested model](https://github.com/M0ntanus/KeyRest/issues/new/choose). Include the laptop model, Windows version, tray mode and the exact key that still responds. A star helps other Windows users discover KeyRest if it solved your problem.

## License

The standalone core is [MIT licensed](LICENSE). The optional [G-Helper](https://github.com/seerge/g-helper) patch in [ASUS](ASUS/) is distributed separately under [GPLv3](ASUS/LICENSE). KeyRest is independent of ASUS and the upstream G-Helper project.
