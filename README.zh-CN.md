# KeyRest · 键盘过滤驱动实验分支

[**下载稳定版 v1.4.0**](https://github.com/M0ntanus/KeyRest/releases/tag/v1.4.0) · [便携版源码](https://github.com/M0ntanus/KeyRest/tree/main) · [English](README.md)

> **本分支仅供源码审阅和模拟测试。** 原型从 v1.3.0 分出。内核驱动尚未签名，也未在真机加载验证，没有安装包。请保留 Windows 的驱动安全检查。

## 研究目标

能否通过一次托盘点击，在 Windows 处理快捷键前统一拦截实体键盘输入，同时让鼠标继续工作？

[KMDF 过滤驱动](driver/KeyRestFilter.c)对已接入的键盘通道整批放行或拦截输入。[共用的 C 逻辑](driver/Gate.h)无需识别具体按键或组合键。[托盘控制程序](DriverLock.cs)持续确认锁定状态。如果控制程序停止续期，按设计，最后一次续期后最多约两秒即可恢复放行。

只有经过该过滤驱动的键盘数据才受控制。固件动作、独立媒体键、无线通信开关、厂商热键和软件生成的输入可能走其他通道。各类设备的实际覆盖范围仍需验证。

![实验版托盘在模拟测试中的两种状态](docs/zh.png)

## 验证范围

- [构建和测试说明](driver/README.md)列出了 x64、ARM64 编译方法、模拟设备和正式发布前的检查项。
- [原生测试](driver/tests/GateTests.c)覆盖整批输入、设备断开、超时放行和模拟 24 小时锁定。[托盘测试](Checks.cs)通过模拟设备执行。测试结果无法证明真机兼容性。
- 实验版客户端使用 `KeyRest.cs`、`DriverLock.cs` 和 `LoginStartup.cs`。原有的键盘钩子、Windows 筛选键、HID 辅助程序及华硕联动没有编入本实验版。

日常擦键盘或防止误触，请使用[便携稳定版](https://github.com/M0ntanus/KeyRest/tree/main)。正式版无需加载本分支的驱动。

## 许可证

独立的 KeyRest 代码采用 [MIT 许可证](LICENSE)。可选的 [G-Helper 补丁](ASUS/)沿用 [GPLv3 许可证](ASUS/LICENSE)。
