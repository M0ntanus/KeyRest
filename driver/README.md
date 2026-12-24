# KeyRest keyboard input experiment

**Source and offline tests only.** The [experiment branch](../README.md) was forked from v1.3.0. The [stable v1.4.0 download](https://github.com/M0ntanus/KeyRest/releases/tag/v1.4.0) uses the portable implementation. This experiment provides no driver installation, signing or deployment package.

## Data path

- A KMDF keyboard filter uses the [keyboard connection callback](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/kbdmou/ni-kbdmou-ioctl_internal_keyboard_connect) to pass an opaque batch to the original destination, or to consume the entire batch. There is no scan-code list or mouse filter.
- A single exclusive controller has a version check and three commands to take, renew or release a lock. Its file cleanup opens the gate. If the UI stops renewing, the callback passes input again after at most two seconds. A stale heartbeat cannot start another lock. An active controller can keep a lock for hours.
- The development device restricts access to administrators and SYSTEM. The client checks for a local desktop, mouse presence and pre-held keys. None of these checks is a security boundary. The controller has no method to read or inject input.
- This experiment only covers devices on a keyboard class stack that actually connects through the filter. Power buttons, firmware, separate consumer-control interfaces, injected input and vendor-side actions need not follow this path. Coverage of every physical keyboard cannot be inferred from a successful connection.

## Build in isolation

On Windows x64 with PowerShell 7, .NET 10 SDK, and .NET Framework 4.8, run `./Build.ps1 -Restore` from the repository root. The optional restore fetches the locked Microsoft SDK/WDK NuGet packages and Zig 0.14.1, with signature and archive checksum checks. The lab uses the Clang/LLD binaries shipped with Zig. Pass `-ToolDirectory` to reuse an isolated tools folder. Output is in `bin/lab`. Do not install the unsigned images.

The build compiles x64 and ARM64, examines PE headers, and executes user-mode tests on x64. The tests link the same C gate to the C# client via a simulated device and a virtual clock. They do not execute the kernel driver. A local 24-hour simulation does not establish hardware compatibility.

| Component | Evidence available |
| --- | --- |
| [Input path](KeyRestFilter.c) | Compiled for x64 and ARM64. No kernel loading or hardware testing. |
| [Gate](Gate.h) | [Portable tests](tests/GateTests.c) cover batches, expiry, client close and device changes. |
| [Controller](../DriverLock.cs) | [Tray tests](../Checks.cs) run against a [mock device](tests/MockDevice.c) with simulated time. |

## Requirements before distribution

Use the supported WDK release toolchain, review access control and a least-privilege controller for normal startup, create and verify a signed deployment and rollback package, and follow [Microsoft driver signing guidance](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings). The development client cannot control the device from a standard startup token. There is no installation script or production INF here.

Before release, test real USB, Bluetooth, virtual and integrated keyboards with independent pointer input, Driver Verifier, memory integrity, secure-desktop transitions, shutdown, pre-held keys, multiple sessions, hot plug, sleep, failed installation, upgrade and recovery. Verify that physically unavailable or unsupported keyboards never produce a misleading success indicator. Do not disable platform security features to run this prototype.
