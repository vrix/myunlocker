using System.Diagnostics;

namespace MyUnlocker;

public static class TargetOperations
{
    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public static void Delete(string path)
    {
        if (File.Exists(path))
        {
            ClearReadOnlyAttribute(path);
            File.Delete(path);
        }
        else if (Directory.Exists(path))
        {
            ClearReadOnlyAttributes(path);
            Directory.Delete(path, recursive: true);
        }
        else
        {
            throw new FileNotFoundException("目标不存在。", path);
        }
    }

    private static void ClearReadOnlyAttributes(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            ClearReadOnlyAttribute(directory);

            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(entry);
                ClearReadOnlyAttribute(entry, attributes);
                if ((attributes & FileAttributes.Directory) != 0 &&
                    (attributes & FileAttributes.ReparsePoint) == 0)
                    pending.Push(entry);
            }
        }
    }

    private static void ClearReadOnlyAttribute(string path) =>
        ClearReadOnlyAttribute(path, File.GetAttributes(path));

    private static void ClearReadOnlyAttribute(string path, FileAttributes attributes)
    {
        if ((attributes & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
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
