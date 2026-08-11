using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MyUnlocker;

public static class RestartManager
{
    private const int ErrorMoreData = 234;
    private const int MaxAppName = 255;
    private const int MaxServiceName = 63;

    public static IReadOnlyList<LockingProcess> FindLockingProcesses(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = Path.GetFullPath(path);
        var resources = GetResources(path);

        var key = Guid.NewGuid().ToString("N");
        var result = RmStartSession(out var session, 0, key);
        if (result != 0)
            throw new Win32Exception(result);

        try
        {
            if (resources.Length == 0)
                return [];

            result = RmRegisterResources(session, (uint)resources.Length, resources, 0, null, 0, null);
            if (result != 0)
                throw new Win32Exception(result);

            uint needed = 0;
            uint count = 0;
            uint reasons = 0;
            result = RmGetList(session, out needed, ref count, null, ref reasons);
            if (result == 0)
                return [];
            if (result != ErrorMoreData)
                throw new Win32Exception(result);

            var processes = new RM_PROCESS_INFO[needed];
            count = needed;
            result = RmGetList(session, out needed, ref count, processes, ref reasons);
            if (result != 0)
                throw new Win32Exception(result);

            return processes.Take((int)count)
                .Select(p => new LockingProcess(
                    p.Process.dwProcessId,
                    TryGetProcessName(p.Process.dwProcessId),
                    p.strAppName,
                    p.ApplicationType.ToString()))
                .DistinctBy(p => p.ProcessId)
                .OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        finally
        {
            RmEndSession(session);
        }
    }

    private static string[] GetResources(string path)
    {
        if (!Directory.Exists(path))
            return [path];

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            ReturnSpecialDirectories = false
        };
        return Directory.EnumerateFiles(path, "*", options).ToArray();
    }

    private static string TryGetProcessName(int processId)
    {
        try
        {
            return System.Diagnostics.Process.GetProcessById(processId).ProcessName;
        }
        catch
        {
            return $"PID {processId}";
        }
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint sessionHandle, int sessionFlags, string sessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(
        uint sessionHandle,
        uint fileCount,
        string[] fileNames,
        uint applicationCount,
        RM_UNIQUE_PROCESS[]? applications,
        uint serviceCount,
        string[]? serviceNames);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(
        uint sessionHandle,
        out uint processInfoNeeded,
        ref uint processInfoCount,
        [In, Out] RM_PROCESS_INFO[]? processInfo,
        ref uint rebootReasons);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint sessionHandle);

    [StructLayout(LayoutKind.Sequential)]
    private struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    private enum RM_APP_TYPE
    {
        Unknown = 0,
        MainWindow = 1,
        OtherWindow = 2,
        Service = 3,
        Explorer = 4,
        Console = 5,
        Critical = 1000
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxAppName + 1)]
        public string strAppName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxServiceName + 1)]
        public string strServiceShortName;

        public RM_APP_TYPE ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;

        [MarshalAs(UnmanagedType.Bool)]
        public bool bRestartable;
    }
}
