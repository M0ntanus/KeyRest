# KeyRest · Windows 键盘锁

**单击锁住键盘，鼠标照常使用。** 擦键盘、把书放在笔记本上，或防止猫踩键盘时，不用退出正在看的视频或关闭文档。

[**下载 KeyRest.exe**](https://github.com/M0ntanus/KeyRest/releases/latest/download/KeyRest.exe) · [版本说明与校验值](https://github.com/M0ntanus/KeyRest/releases/latest) · [English](README.md)

![键盘休息托盘菜单，薄荷绿开锁和珊瑚红闭锁](docs/zh.png)

*左图展示 Windows 标准模式，右图展示接入可选华硕联动后的锁定状态。两种模式的操作完全相同。*

## 怎么用

1. 下载并双击 **KeyRest.exe**。在任务栏时钟旁找小锁，没看到就点 **∧** 展开隐藏图标。
2. 单击**薄荷绿开锁**，图标变成**珊瑚红闭锁**。这时仍能用鼠标点击、滚动和切换窗口。
3. 先拿开压在键盘上的物品，再单击**红色小锁**，即可恢复输入。

右键可以查看联动状态或选择「解锁并退出」。没有倒计时、密码或解锁快捷键。每次启动都默认解锁，界面会按 Windows 显示语言选择中文或英文。

> **第一次建议在空白记事本里试用。** 锁定前确认鼠标可用，放书时避开电源键。离开电脑时请用 Windows 锁屏保护账号。

## 可以锁住哪些键？

| 输入类型 | 锁定期间的表现 |
| --- | --- |
| 笔记本内置键盘、USB 和蓝牙键盘 | 一起过滤 Windows 传来的普通按下和松开事件，不能单独保留外接键盘。 |
| 音量、播放、浏览器快捷键、功能键 | 走 Windows 键盘事件的可以拦截。走固件或厂商服务的可能仍然有效。 |
| 鼠标移动、点击、滚轮 | 可以使用。模拟键盘输入的鼠标宏可能被拦截。 |
| 华硕 / ROG 的 M 键、Fn 组合键 | 可选的 [G-Helper 联动补丁](ASUS/README.md#中文说明) 能过滤部分机型的麦克风静音、键盘背光等事件。 |
| 电源键、Ctrl+Alt+Delete、安全桌面、原始输入 | 无法保证拦截。部分游戏和高权限应用也可能响应按键。 |

**Windows 标准热键**是各品牌电脑默认使用的模式。检测到兼容的联动版 G-Helper 后才会显示 **ASUS 热键已联动**。单独使用原版 G-Helper 或奥创不会启用增强功能。主程序不安装驱动，也不会替换厂商软件。

## 安装与排查

- **运行环境**　面向 Windows 10/11 桌面和 .NET Framework 4.x。主程序采用 AnyCPU 编译。开发机为 Windows 11 x64 的 ROG Strix G16 G614FR，其他机型需要实测反馈。
- **开机自启**　把 EXE 放到固定目录，按 Win + R 输入 `shell:startup`，将快捷方式放入打开的文件夹。便携版不会自动添加启动项。
- **找不到图标**　先检查隐藏图标。若托盘无响应，可以用鼠标在任务管理器里结束 KeyRest 进程，系统会释放键盘钩子。
- **提示未知发布者**　当前版本没有代码签名。可审阅源码并自行编译，或用 PowerShell 执行 `Get-FileHash .\KeyRest.exe -Algorithm SHA256`，对照发布页校验值检查下载文件。
- **卸载**　退出程序，删除自己添加的启动快捷方式和 EXE 即可。

## 原理与隐私

[KeyboardLock.cs](KeyboardLock.cs) 只在锁定时用独立线程安装 Windows 低级键盘钩子。锁定前已经按住的键允许松开一次，减少修饰键卡住的情况。主程序不保存输入历史，不写按键日志，不联网。可选联动通过当前登录会话的命名事件传递锁定状态。

## 编译与反馈

在 Windows 上打开 PowerShell，进入仓库根目录，运行 `.\Build.ps1`。脚本调用 .NET Framework 自带的 C# 编译器，分别检查中英文界面和按键策略，再生成 `KeyRest.exe`。测试使用独立信号和放行输入的钩子，不会锁住正在使用的键盘。

欢迎[提交机型兼容性反馈](https://github.com/M0ntanus/KeyRest/issues/new/choose)。请附上电脑型号、Windows 版本、托盘模式和仍然生效的按键。如果 KeyRest 帮到了你，欢迎点一颗 Star，让更多人发现它。

## 许可证

独立主程序采用 [MIT 许可证](LICENSE)。[ASUS 目录](ASUS/) 内的可选 [G-Helper](https://github.com/seerge/g-helper) 补丁采用 [GPLv3](ASUS/LICENSE)。KeyRest 是独立项目，与华硕及 G-Helper 官方无隶属关系。
