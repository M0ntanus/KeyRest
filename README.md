# KeyRest · Keyboard filter experiment

[**Get the stable v1.4.0 app**](https://github.com/M0ntanus/KeyRest/releases/tag/v1.4.0) · [Portable source](https://github.com/M0ntanus/KeyRest/tree/main) · [简体中文说明](README.zh-CN.md)

> **Experimental source only.** This branch started from v1.3.0. The kernel driver is unsigned and has never been loaded on a test machine. There is no installer. Keep Windows driver security enabled.

## What this explores

Can a single tray click stop ordinary physical keyboard input before Windows processes shortcuts, while leaving the mouse usable?

The [KMDF filter](driver/KeyRestFilter.c) makes one decision for an entire batch of keyboard input on each connected keyboard stack. The [shared C logic](driver/Gate.h) does not inspect individual scan codes. The experimental [tray controller](DriverLock.cs) renews the lock while it is responsive. If renewal stops, the design lets input through again within two seconds of the last renewal.

Only input passing through an attached filter is in scope. Firmware actions, independent media or radio controls, vendor hotkeys and software-generated input can take other paths. The experiment makes no claim of universal device coverage.

![Simulated tray states in the experimental build](docs/en.png)

## What you can verify

- [Build and test notes](driver/README.md) cover x64 and ARM64 compilation, the simulated device and the release checklist.
- [Native tests](driver/tests/GateTests.c) exercise batches, disconnects, expiry and 24 hours of simulated operation. [Tray tests](Checks.cs) use a mock control device. A passing test does not establish real keyboard compatibility.
- The experimental build uses `KeyRest.cs`, `DriverLock.cs` and `LoginStartup.cs`. The portable hook, Windows Filter Keys, HID helper and ASUS bridge in the original source tree are excluded from this build.

Use the [portable version](https://github.com/M0ntanus/KeyRest/tree/main) for everyday keyboard cleaning. The stable download stays independent of this branch.

## License

The standalone KeyRest code is [MIT licensed](LICENSE). The optional [G-Helper patch](ASUS/) retains its [GPLv3 license](ASUS/LICENSE).
