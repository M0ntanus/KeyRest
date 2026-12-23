# Hotkey compatibility / 热键适配

[中文说明](#中文说明)

## How KeyRest decides

Windows gives [Xbox Game Bar shortcuts an exception to keyboard hooks](https://learn.microsoft.com/en-us/windows/win32/dxtecharts/disabling-shortcut-keys-in-games). KeyRest therefore also uses [Windows Filter Keys](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-filterkeys) on the interactive desktop. With Filter Keys available and initially off, the tray and helper read independent snapshots. The tray waits for the helper to confirm a match before it sets SlowKeys with a 20,000 ms acceptance delay and disables repeat, sounds and the right Shift accessibility shortcut for the duration of the filter. It uses no profile update flag. This affects all keys that pass through that Windows filter. The keyboard hardware stays connected. Long holds, firmware actions and applications using other input paths can still get through.

The tray and helper can each restore the original snapshot when the current values still match KeyRest's configuration. An already active filter or a conflicting change is left alone. If the recovery helper exits unexpectedly, the tray releases the lock. No separate service runs at sign-in.

The ordinary Windows hook handles key messages. Elevated locks also inspect present HID collections using the Windows Configuration Manager. Only siblings of one active keyboard collection (usage 0001:0006) under the **same immediate parent** qualify. A single unambiguous flight switch (0001:000C) or consumer control (000C:0001) can be paused in each such group. KeyRest skips disabled or ambiguous targets and rechecks identity, usage and state before every change. It never toggles the parent. The same rule works without a manufacturer database, but a receiver may group several physical controls together.

A separate helper owns the changes, waits for the tray pipe to close, and retries restoration. It does not request persistent disablement. A supervisor or task manager that terminates the whole process tree can prevent immediate restoration. Restart Windows in that case.

## Integrating another hotkey utility

Read the manual-reset Windows event `Local\KeyRest.Lock.1` in the same login session, opening with **Synchronize** access only. Check with a zero timeout and close the handle immediately. Ignore a recognized key action only when signalled. Treat missing, inaccessible, or unknown events as unlocked. Do not cache the handle across checks, as holding it open can keep a stale signal alive after a crash.

Use this for input convenience only. Any local client might create a named event. Never authorize a privileged operation from that signal. Keep key releases, charging, thermal, posture, power and device notifications working. The ASUS patch demonstrates this separation. Other manufacturer utilities require their own integration.

## Fail-open behavior

The tray checks in every 750 ms while locked. The hook thread checks elapsed monotonic time independently. If the tray stalls for six seconds during a settled lock, the callback passes input and the hook thread resets the bridge signal. The helper also detects a missing message or a closed pipe and attempts to restore the desktop filter and its own HID changes. An expired check-in cannot silently start a new lock. Startup has a separate grace period for the device handshake. These checks do not guarantee recovery if Windows or multiple processes freeze together.

## Verification

- Physical Win + G opened Game Bar under the hook alone on one Windows 11 ASUS ROG Strix G16 G614FR. With the added filter it did not open while locked and worked again after unlock. HDR switching, screenshots, recording and microphone toggles were not triggered in this test.
- On that system, all six Filter Keys fields matched their original values after a normal release, loss of the tray process and loss of the helper in separate lifecycle tests. Automated tests use simulated settings and key messages. The simulated sequences cannot prove that a particular Windows subsystem honors the hook.

- Windows 11 x64, ASUS ROG Strix G16 G614FR. The flight and consumer collections both reported Windows problem code 22 during a controlled test, then returned to 0. The keyboard, vendor and system-control collections remained enabled. The airplane setting did not change. This checks device state, not every physical key.
- Simulated key-down, repeat, release, system messages and pre-held keys. Tests cover duplicate collections, unrelated devices, existing disabled state, partial failures, restore retries and session release.
- The G-Helper patch targets v0.291. Simulated event dispatch covers ROG Ally and non-Ally routes. No claim of full model coverage.

[Windows HID usage table](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/top-level-collections-opened-by-windows-for-system-use) · [Configuration Manager disable flags](https://learn.microsoft.com/en-us/windows/win32/api/cfgmgr32/nf-cfgmgr32-cm_disable_devnode)

## 中文说明

锁定后托盘每 750 毫秒报一次运行状态。正常锁定时长没有上限。完成初始化后，托盘持续约 6 秒没有响应，钩子线程会放行输入并清除联动信号。辅助进程也会在消息超时或管道断开后尝试恢复筛选键及本次停用的接口。过期的状态消息无法重新上锁。系统整体卡死或多个进程同时失效时，无法保证及时恢复。

微软说明 [Xbox Game Bar 快捷键可以绕过普通键盘钩子](https://learn.microsoft.com/en-us/windows/win32/dxtecharts/disabling-shortcut-keys-in-games)。因此锁定时也会对当前桌面应用 [Windows 筛选键](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-filterkeys)。只有系统支持且原先没有开启筛选键，主程序和辅助进程分别读取的配置一致，才会临时把慢速键等待时间设为 20 秒，同时停用重复、提示音和右 Shift 筛选键开关。设置不写入用户配置。键盘设备保持连接，持续长按、固件按键或使用其他输入通道的程序仍可能生效。

解锁时先检查当前状态是否仍与本次设置一致，避免覆盖用户在锁定期间做的修改。主程序和辅助进程都能恢复原值，若辅助进程意外退出，主程序会解锁。

普通模式处理 Windows 键盘消息。增强模式检查当前 HID 设备树。只有同一个直接父节点下存在唯一且启用的键盘子接口（0001:0006）时，才会考虑独立飞行模式开关（0001:000C）和消费控制接口（000C:0001）。同类目标不唯一、原先已停用、无法识别的设备会跳过。更改前重新核对设备身份、用途和状态。接收器可能把多个实体按键归在同一子接口下。

辅助进程通过管道等待主程序解锁或退出，仅恢复本次成功停用的接口。若整个进程树被同时强制结束，请重启 Windows。

其他厂商热键工具可在同一登录会话中以 Synchronize 权限打开手动重置事件 `Local\KeyRest.Lock.1`，用零超时读取，立即释放句柄。仅在信号有效时忽略已确认的热键动作。信号缺失、无法读取或事件用途不明时照常处理。不要长期持有句柄，也不要用此信号授权特权操作。始终保留按键释放、充电、散热、设备姿态和电源通知。

在 Windows 11 x64 的 ROG Strix G16 G614FR 上，实体 Win + G 在仅有钩子时能打开 Game Bar，加上系统过滤后锁定期间没有弹出，解锁后恢复。正常解锁、主程序退出、辅助进程退出三项测试后，筛选键的六个字段均与初始值相同。未触发 HDR、截图、录屏或麦克风切换。模拟按键序列只能验证拦截逻辑。

同机的两个目标接口均经测试从正常变为已禁用，再恢复正常。全程飞行模式未切换，键盘、厂商与系统控制接口保持启用。其余验证包含模拟键盘事件、异常恢复和 G-Helper 分发测试，未逐个品牌、逐个物理按键实测。
