using MyUnlocker;
using System.Diagnostics;
using System.Runtime.InteropServices;

if (HandleScanCoordinator.TryRunWorkerCommand(args, out var workerExitCode))
    return workerExitCode;

if (args is ["scan", var scanPath])
{
    foreach (var process in LockDetector.FindLockingProcesses(scanPath))
        Console.WriteLine($"{process.ProcessId}\t{process.Name}\t{process.Type}");
    return 0;
}

if (args is ["hold", var lockedPath])
{
    using var stream = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    Console.WriteLine("READY");
    Console.Out.Flush();
    Console.ReadLine();
    return 0;
}

if (args is ["hold-directory", var lockedDirectory])
{
    using var handle = DirectoryLock.Open(lockedDirectory);
    Console.WriteLine("READY");
    Console.Out.Flush();
    Console.ReadLine();
    return 0;
}

var failures = new List<string>();
Run("右键菜单命令正确引用路径", () =>
{
    var command = ShellIntegration.BuildCommand(@"C:\Program Files\MyUnlocker\MyUnlocker.exe");
    Assert(command == "\"C:\\Program Files\\MyUnlocker\\MyUnlocker.exe\" \"%1\"", "命令行引用不正确");
});

Run("映射盘路径转换为 UNC", () =>
{
    var path = MappedPathResolver.Combine(@"\\server\share", @"Z:\folder name\a.txt");
    Assert(path == @"\\server\share\folder name\a.txt", "UNC 路径转换不正确");
});

Run("管理员删除命令模式", () =>
{
    var path = Path.GetTempFileName();
    var handled = ElevatedOperations.TryRunCommand(["--elevated-delete", path], out var exitCode);
    Assert(handled && exitCode == 0 && !File.Exists(path), "管理员删除命令未完成");
});

Run("管理员命令保留失败类型", () =>
{
    var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    var handled = ElevatedOperations.TryRunCommand(["--elevated-delete", path], out var exitCode);
    Assert(handled && exitCode == 4, "目标不存在的失败类型不正确");
});

Run("删除文件", () =>
{
    var path = Path.GetTempFileName();
    TargetOperations.Delete(path);
    Assert(!File.Exists(path), "文件仍然存在");
});

Run("递归删除目录", () =>
{
    var path = Path.Combine(Path.GetTempPath(), "myunlocker-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(path, "child"));
    File.WriteAllText(Path.Combine(path, "child", "a.txt"), "test");
    TargetOperations.Delete(path);
    Assert(!Directory.Exists(path), "目录仍然存在");
});

Run("递归删除含只读文件的目录", () =>
{
    var path = Path.Combine(Path.GetTempPath(), "myunlocker-readonly-" + Guid.NewGuid().ToString("N"));
    var child = Path.Combine(path, "child");
    var file = Path.Combine(child, "a.txt");
    Directory.CreateDirectory(child);
    File.WriteAllText(file, "test");
    File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.ReadOnly);
    TargetOperations.Delete(path);
    Assert(!Directory.Exists(path), "含只读文件的目录仍然存在");
});

Run("不存在的目标", () =>
{
    var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try { TargetOperations.Delete(path); }
    catch (FileNotFoundException) { return; }
    throw new Exception("应抛出 FileNotFoundException");
});

Run("检测独立进程的文件占用", () =>
{
    var path = Path.GetTempFileName();
    var start = new ProcessStartInfo(Environment.ProcessPath!, $"hold \"{path}\"")
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        UseShellExecute = false
    };
    using var holder = Process.Start(start) ?? throw new Exception("无法启动占用测试进程");
    try
    {
        Assert(holder.StandardOutput.ReadLine() == "READY", "占用测试进程未就绪");
        var locking = RestartManager.FindLockingProcesses(path);
        Assert(locking.Any(p => p.ProcessId == holder.Id), "未找到实际占用文件的进程");
    }
    finally
    {
        holder.StandardInput.WriteLine();
        holder.WaitForExit(5000);
        File.Delete(path);
    }
});

Run("检测目录内文件的占用", () =>
{
    var directory = Path.Combine(Path.GetTempPath(), "myunlocker-lock-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    var path = Path.Combine(directory, "locked.txt");
    File.WriteAllText(path, "test");
    var start = new ProcessStartInfo(Environment.ProcessPath!, $"hold \"{path}\"")
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        UseShellExecute = false
    };
    using var holder = Process.Start(start) ?? throw new Exception("无法启动占用测试进程");
    try
    {
        Assert(holder.StandardOutput.ReadLine() == "READY", "占用测试进程未就绪");
        var locking = RestartManager.FindLockingProcesses(directory);
        Assert(locking.Any(p => p.ProcessId == holder.Id), "扫描目录时未找到占用其中文件的进程");
    }
    finally
    {
        holder.StandardInput.WriteLine();
        holder.WaitForExit(5000);
        Directory.Delete(directory, recursive: true);
    }
});

Run("检测直接占用空目录的进程", () =>
{
    var directory = Path.Combine(Path.GetTempPath(), "myunlocker-directory-handle-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    var start = new ProcessStartInfo(Environment.ProcessPath!, $"hold-directory \"{directory}\"")
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        UseShellExecute = false
    };
    using var holder = Process.Start(start) ?? throw new Exception("无法启动目录占用测试进程");
    try
    {
        Assert(holder.StandardOutput.ReadLine() == "READY", "目录占用测试进程未就绪");
        var candidates = HandleScanner.GetCandidateProcessIds(directory);
        Assert(candidates.Contains(holder.Id), "目录占用进程未进入候选列表");
        Assert(HandleScanner.ProcessHasHandle(directory, holder.Id), "按 PID 扫描未匹配目录句柄");
        var locking = LockDetector.FindLockingProcesses(directory);
        Assert(locking.Any(p => p.ProcessId == holder.Id), "未找到直接占用空目录的进程");
    }
    finally
    {
        holder.StandardInput.WriteLine();
        holder.WaitForExit(5000);
        Directory.Delete(directory);
    }
});

if (failures.Count > 0)
{
    Console.Error.WriteLine(string.Join(Environment.NewLine, failures));
    return 1;
}

Console.WriteLine("全部核心测试通过。");
return 0;

void Run(string name, Action action)
{
    try
    {
        action();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"FAIL {name}: {ex.Message}");
    }
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static class DirectoryLock
{
    public static Microsoft.Win32.SafeHandles.SafeFileHandle Open(string path)
    {
        var handle = CreateFile(path, 1, 3, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
        if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return handle;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(
        string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
}
