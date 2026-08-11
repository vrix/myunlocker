# MyUnlocker

一个无第三方依赖的 Windows 文件占用查看与删除工具。它使用 Windows Restart Manager API 查找占用目标的程序，可结束所选进程后重试删除。

## 使用

1. 启动 `MyUnlocker.exe`。
2. 将无法删除的文件或目录拖入窗口（或输入路径）。
3. 点击“查找占用”。
4. 保存其他程序中的工作后，选择占用进程并点击“解锁并删除”。

点击“添加右键菜单”后，可以右键文件或文件夹并选择“使用 MyUnlocker 查找占用”。Windows 11 中该入口通常位于“显示更多选项”内。移动 `MyUnlocker.exe` 后需要重新添加右键菜单。

映射盘符暂时不可见时，MyUnlocker 会通过 Windows 网络映射和当前用户配置，自动将任意映射盘路径转换为实际 UNC 路径。远程服务器或其他电脑上的占用进程需要在文件服务器端处理。

MyUnlocker 主界面默认以普通权限运行，因此支持从资源管理器直接拖放。结束受保护进程或删除受保护目标遇到权限不足时，才会请求一次 UAC 管理员授权。不要结束不认识的系统进程；强制结束进程会丢失其中未保存的数据。

直接占用目录句柄的场景使用隔离子进程按 PID 扫描：常见开发/部署后台进程优先，单个查询超时会被终止，避免文件系统或网络驱动句柄拖住主界面。

## 构建

```powershell
dotnet build MyUnlocker.slnx -c Release
dotnet run --project MyUnlocker.Tests -c Release
.\build-release.ps1
```

发布脚本会编译并调用 MySignTool 签名主程序，生成便携 ZIP，再调用 NSIS 制作并签名安装包。安装包输出到 `artifacts/installer`，文件名包含版本号、发布时间和 Git commit ID。

运行前需要在 MySignTool GUI 中把 `artifacts/win-x64` 添加为“通用目录”项目并保存默认证书。默认自动查找同级 `signtoolgui` 项目的 Release CLI 和标准 NSIS 安装路径，也可通过 `MYSIGNTOOL_CLI`、`MYSIGNTOOL_PROJECT`、`MAKENSIS_EXE` 环境变量覆盖。
