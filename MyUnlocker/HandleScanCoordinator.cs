using System.Diagnostics;
using System.Collections.Concurrent;

namespace MyUnlocker;

public static class HandleScanCoordinator
{
    public const int MatchExitCode = 20;
    public const int NoMatchExitCode = 21;
    public const int ErrorExitCode = 22;
    private const int WorkerTimeoutMilliseconds = 3000;
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(6);

    public static IReadOnlyList<LockingProcess> FindLockingProcesses(string path)
    {
        var candidates = HandleScanner.GetCandidateProcessIds(path);
        var timer = Stopwatch.StartNew();
        var matchedProcessId = 0;
        var queue = new ConcurrentQueue<int>(candidates);
        var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            while (Volatile.Read(ref matchedProcessId) == 0 && timer.Elapsed < TotalTimeout &&
                queue.TryDequeue(out var processId))
            {
                if (RunWorker(path, processId))
                    Interlocked.CompareExchange(ref matchedProcessId, processId, 0);
            }
        })).ToArray();
        Task.WaitAll(workers);

        return matchedProcessId == 0 ? [] : [CreateProcess(matchedProcessId)];
    }

    public static bool TryRunWorkerCommand(string[] args, out int exitCode)
    {
        exitCode = ErrorExitCode;
        if (args is not ["--scan-handle-process", var processIdText, var path] ||
            !int.TryParse(processIdText, out var processId))
            return false;

        try
        {
            exitCode = HandleScanner.ProcessHasHandle(path, processId) ? MatchExitCode : NoMatchExitCode;
        }
        catch
        {
            exitCode = ErrorExitCode;
        }
        return true;
    }

    private static bool RunWorker(string path, int processId)
    {
        using var worker = new Process
        {
            StartInfo = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        worker.StartInfo.ArgumentList.Add("--scan-handle-process");
        worker.StartInfo.ArgumentList.Add(processId.ToString());
        worker.StartInfo.ArgumentList.Add(path);

        try
        {
            if (!worker.Start())
                return false;
            if (worker.WaitForExit(WorkerTimeoutMilliseconds))
                return worker.ExitCode == MatchExitCode;

            worker.Kill(entireProcessTree: true);
            worker.WaitForExit(1000);
            return false;
        }
        catch
        {
            try { if (!worker.HasExited) worker.Kill(entireProcessTree: true); } catch { }
            return false;
        }
    }

    private static LockingProcess CreateProcess(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return new LockingProcess(processId, process.ProcessName, process.MainWindowTitle, "目录句柄");
        }
        catch
        {
            return new LockingProcess(processId, $"PID {processId}", string.Empty, "目录句柄");
        }
    }
}
