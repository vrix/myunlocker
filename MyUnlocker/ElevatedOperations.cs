using System.ComponentModel;
using System.Diagnostics;
using System.Security;

namespace MyUnlocker;

public enum ElevatedOperationResult
{
    Succeeded,
    Canceled,
    AccessDenied,
    SharingViolation,
    NotFound,
    Failed
}

public static class ElevatedOperations
{
    private const int AccessDeniedExitCode = 2;
    private const int SharingViolationExitCode = 3;
    private const int NotFoundExitCode = 4;

    public static bool TryRunCommand(string[] args, out int exitCode)
    {
        exitCode = 1;
        try
        {
            if (args is ["--elevated-delete", var path])
            {
                TargetOperations.Delete(path);
                exitCode = 0;
                return true;
            }
            if (args is ["--elevated-kill", var processIds])
            {
                foreach (var processId in processIds.Split(',').Select(int.Parse))
                    TargetOperations.Kill(processId);
                exitCode = 0;
                return true;
            }
        }
        catch (Exception exception)
        {
            exitCode = GetFailureExitCode(exception);
            return true;
        }
        return false;
    }

    public static ElevatedOperationResult Delete(string path) => RunElevated("--elevated-delete", path);

    public static ElevatedOperationResult Kill(IEnumerable<int> processIds) =>
        RunElevated("--elevated-kill", string.Join(',', processIds));

    public static string GetFailureMessage(ElevatedOperationResult result) => result switch
    {
        ElevatedOperationResult.Canceled => "管理员授权已取消。",
        ElevatedOperationResult.AccessDenied => "管理员进程仍被系统拒绝访问，请检查目标的所有者或访问控制权限。",
        ElevatedOperationResult.SharingViolation => "目标仍被其他进程占用。",
        ElevatedOperationResult.NotFound => "目标在操作期间已不存在。",
        _ => "管理员操作失败。"
    };

    public static bool IsAccessDenied(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException ||
        exception is Win32Exception { NativeErrorCode: 5 };

    private static ElevatedOperationResult RunElevated(string operation, string argument)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };
        process.StartInfo.ArgumentList.Add(operation);
        process.StartInfo.ArgumentList.Add(argument);

        try
        {
            if (!process.Start())
                return ElevatedOperationResult.Failed;
            process.WaitForExit();
            return process.ExitCode switch
            {
                0 => ElevatedOperationResult.Succeeded,
                AccessDeniedExitCode => ElevatedOperationResult.AccessDenied,
                SharingViolationExitCode => ElevatedOperationResult.SharingViolation,
                NotFoundExitCode => ElevatedOperationResult.NotFound,
                _ => ElevatedOperationResult.Failed
            };
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return ElevatedOperationResult.Canceled;
        }
    }

    private static int GetFailureExitCode(Exception exception)
    {
        if (IsAccessDenied(exception))
            return AccessDeniedExitCode;
        if (exception is FileNotFoundException or DirectoryNotFoundException)
            return NotFoundExitCode;
        if (exception is IOException && (exception.HResult & 0xffff) is 32 or 33)
            return SharingViolationExitCode;
        return 1;
    }
}
