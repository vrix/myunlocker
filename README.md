# MyUnlocker

一个无第三方依赖的 Windows 文件占用查看与删除工具。它使用 Windows Restart Manager API 查找占用目标的程序，可结束所选进程后重试删除。

## 使用

1. 启动 `MyUnlocker.exe`。
2. 将无法删除的文件或目录拖入窗口（或输入路径）。
3. 点击“查找占用”。
4. 保存其他程序中的工作后，选择占用进程并点击“解锁并删除”。

点击“添加右键菜单”后，可以右键文件或文件夹并选择“使用 MyUnlocker 查找占用”。Windows 11 中该入口通常位于“显示更多选项”内。移动 `MyUnlocker.exe` 后需要重新添加右键菜单。

某些系统级进程只有以管理员身份运行时才能结束。不要结束不认识的系统进程；强制结束进程会丢失其中未保存的数据。

## 构建

```powershell
dotnet build MyUnlocker.slnx -c Release
dotnet run --project MyUnlocker.Tests -c Release
dotnet publish MyUnlocker -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```
