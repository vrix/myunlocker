using System.Diagnostics;

namespace MyUnlocker;

public static class TargetOperations
{
    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public static void Delete(string path)
    {
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }
        else if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            throw new FileNotFoundException("目标不存在。", path);
        }
    }

    public static void Kill(int processId)
    {
        if (processId is 0 or 4 || processId == Environment.ProcessId)
            throw new InvalidOperationException("不能结束系统进程或 MyUnlocker 自身。 ");

        using var process = Process.GetProcessById(processId);
        process.Kill(entireProcessTree: false);
        process.WaitForExit(5000);
    }
}
