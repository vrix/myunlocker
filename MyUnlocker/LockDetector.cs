namespace MyUnlocker;

public static class LockDetector
{
    public static IReadOnlyList<LockingProcess> FindLockingProcesses(string path)
    {
        var restartManager = RestartManager.FindLockingProcesses(path);
        var handles = HandleScanner.FindLockingProcesses(path);
        return restartManager.Concat(handles)
            .DistinctBy(process => process.ProcessId)
            .OrderBy(process => process.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }
}
