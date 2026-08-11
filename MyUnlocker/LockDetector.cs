namespace MyUnlocker;

public static class LockDetector
{
    public static IReadOnlyList<LockingProcess> FindLockingProcesses(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            try { return RestartManager.FindLockingProcesses(path); }
            catch { return []; }
        }

        var restartManager = RestartManager.FindLockingProcesses(path);
        return restartManager.Count > 0
            ? restartManager
            : HandleScanCoordinator.FindLockingProcesses(path);
    }
}
