# Hotkey compatibility / 热键适配

[中文说明](#中文说明)

## How KeyRest decides

The ordinary Windows hook handles key messages. Elevated locks also inspect present HID collections using the Windows Configuration Manager. Only siblings of one active keyboard collection (usage 0001:0006) under the **same immediate parent** qualify. A single unambiguous flight switch (0001:000C) or consumer control (000C:0001) can be paused in each such group. KeyRest skips disabled or ambiguous targets and rechecks identity, usage and state before every change. It never toggles the parent. The same rule works without a manufacturer database, but a receiver may group several physical controls together.

A separate helper owns the changes, waits for the tray pipe to close, and retries restoration. It does not request persistent disablement. A supervisor or task manager that terminates the whole process tree can prevent immediate restoration. Restart Windows in that case.

## Integrating another hotkey utility

Read the manual-reset Windows event `Local\KeyRest.Lock.1` in the same login session, opening with **Synchronize** access only. Check with a zero timeout and close the handle immediately. Ignore a recognized key action only when signalled. Treat missing, inaccessible, or unknown events as unlocked. Do not cache the handle across checks, as holding it open can keep a stale signal alive after a crash.

Use this for input convenience only. Any local client might create a named event. Never authorize a privileged operation from that signal. Keep key releases, charging, thermal, posture, power and device notifications working. The ASUS patch demonstrates this separation. Other manufacturer utilities require their own integration.

## Verification

- Windows 11 x64, ASUS ROG Strix G16 G614FR. The flight and consumer collections both reported Windows problem code 22 during a controlled test, then returned to 0. The keyboard, vendor and system-control collections remained enabled. The airplane setting did not change. This checks device state, not every physical key.
- Simulated key-down, repeat, release, system messages and pre-held keys. Tests cover duplicate collections, unrelated devices, existing disabled state, partial failures, restore retries and session release.
- The G-Helper patch targets v0.291. Simulated event dispatch covers ROG Ally and non-Ally routes. No claim of full model coverage.

[Windows HID usage table](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/top-level-collections-opened-by-windows-for-system-use) · [Configuration Manager disable flags](https://learn.microsoft.com/en-us/windows/win32/api/cfgmgr32/nf-cfgmgr32-cm_disable_devnode)

## 中文说明

普通模式处理 Windows 键盘消息。增强模式检查当前 HID 设备树。只有同一个直接父节点下存在唯一且启用的键盘子接口（0001:0006）时，才会考虑独立飞行模式开关（0001:000C）和消费控制接口（000C:0001）。同类目标不唯一、原先已停用、无法识别的设备会跳过。更改前重新核对设备身份、用途和状态。接收器可能把多个实体按键归在同一子接口下。

辅助进程通过管道等待主程序解锁或退出，仅恢复本次成功停用的接口。若整个进程树被同时强制结束，请重启 Windows。

其他厂商热键工具可在同一登录会话中以 Synchronize 权限打开手动重置事件 `Local\KeyRest.Lock.1`，用零超时读取，立即释放句柄。仅在信号有效时忽略已确认的热键动作。信号缺失、无法读取或事件用途不明时照常处理。不要长期持有句柄，也不要用此信号授权特权操作。始终保留按键释放、充电、散热、设备姿态和电源通知。

在 Windows 11 x64 的 ROG Strix G16 G614FR 上，两个目标接口的状态均从正常变为已禁用，再恢复正常。全程飞行模式未切换，键盘、厂商与系统控制接口保持启用。其余验证包含模拟键盘事件、异常恢复和 G-Helper 分发测试，未逐个品牌、逐个物理按键实测。
