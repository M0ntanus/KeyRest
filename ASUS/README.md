# Optional ASUS hotkey bridge

> This optional bridge belongs to the portable app. The [driver experiment](../README.md) does not use it.
>
> 这份联动补丁供便携版使用。[驱动原型](../README.zh-CN.md)未接入该补丁。

[中文说明](#中文说明)

Most users only need [KeyRest.exe](https://github.com/M0ntanus/KeyRest/releases/latest/download/KeyRest.exe). This developer patch is for people who already use G-Helper and want to filter additional laptop hotkeys. It cannot override firmware actions.

**Upstream** — [seerge/g-helper v0.291](https://github.com/seerge/g-helper/tree/f62d584d24d4ea12ff902b873f9127edafbcd742), licensed under [GPLv3](LICENSE). Modifications by M0ntanus, 2026-12-22 and 2026-12-23. The bridge now requests read-only synchronization rights when checking the lock signal. Retain upstream notices and provide corresponding source if distributing modified binaries.

The patch checks a session-local lock event before dispatching selected hotkeys, signals readiness, guards against a duplicate process and skips the normal startup-task rewrite. Charging, posture and LED events are excluded. The event filter was tested with simulated IDs. Other devices, including ROG Ally, need hardware validation.

Use a clean checkout of the pinned revision, Windows x64 and the .NET 10 SDK. From the upstream root, substitute your actual patch path. The last command sets a build variable only in the child shell to skip the upstream build step that closes G-Helper.

```powershell
git apply --check "C:\path\to\GHelper-KeyRest.patch"
git apply "C:\path\to\GHelper-KeyRest.patch"
cmd /c "set GITHUB_ACTIONS=true&& dotnet publish app\GHelper.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o linked"
```

Back up your G-Helper configuration. Quit the original before launching the linked build. Both builds share settings. For rollback, exit the linked build and start the original. This repository does not distribute G-Helper binaries.

## 中文说明

普通用户只需下载主程序。此补丁面向正在使用 G-Helper、希望额外拦截华硕专用热键的开发者，不能覆盖固件直接执行的功能。

补丁基于上方固定的 v0.291 提交，遵循 GPLv3。M0ntanus 于 2026-12-22 添加联动信号、热键过滤和重复启动保护，并跳过原有启动任务重写。2026-12-23 更新为仅申请读取锁定状态所需的同步权限。充电、姿态和指示灯事件会放行。事件编号经过模拟测试，ROG Ally 等设备仍需实机验证。

在 Windows x64 上安装 .NET 10 SDK，准备干净的上游源码，在其根目录执行上方命令，替换补丁路径。最后一行让子进程跳过上游构建时关闭 G-Helper 的步骤。请勿直接将补丁应用到其他版本。

两个版本共用配置。先备份配置、退出原版，再启动联动版。需要恢复时退出联动版，重新启动原版。本仓库不分发 G-Helper 可执行文件。
