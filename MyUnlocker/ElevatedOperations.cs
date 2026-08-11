using System.ComponentModel;
using System.Diagnostics;
using System.Security;

namespace MyUnlocker;

public static class ElevatedOperations
{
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
        catch
        {
            exitCode = 1;
            return true;
        }
        return false;
    }

    public static bool Delete(string path) => RunElevated("--elevated-delete", path);

    public static bool Kill(IEnumerable<int> processIds) =>
        RunElevated("--elevated-kill", string.Join(',', processIds));

    public static bool IsAccessDenied(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException ||
        exception is Win32Exception { NativeErrorCode: 5 };

    private static bool RunElevated(string operation, string argument)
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
                return false;
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return false;
        }
    }
}
