using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MyUnlocker;

public static class HandleScanner
{
    private const int SystemExtendedHandleInformation = 64;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const uint ProcessDuplicateHandle = 0x0040;
    private const uint DuplicateSameAccess = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint ShareAll = 0x00000001 | 0x00000002 | 0x00000004;

    public static IReadOnlyList<LockingProcess> FindLockingProcesses(string path)
    {
        path = Path.GetFullPath(path);
        using var target = CreateFile(path, 0, ShareAll, IntPtr.Zero, OpenExisting, FileFlagBackupSemantics, IntPtr.Zero);
        if (target.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法打开目标进行句柄扫描。 ");

        var targetId = GetFileId(target);
        var handles = GetHandles();
        var ownPid = (nuint)Environment.ProcessId;
        var ownHandle = (nuint)target.DangerousGetHandle();
        var typeIndex = handles.FirstOrDefault(h => h.UniqueProcessId == ownPid && h.HandleValue == ownHandle).ObjectTypeIndex;
        if (typeIndex == 0)
            return [];

        var processHandles = new Dictionary<nuint, IntPtr>();
        var result = new Dictionary<int, LockingProcess>();
        try
        {
            foreach (var entry in handles)
            {
                if (entry.ObjectTypeIndex != typeIndex || entry.UniqueProcessId == ownPid)
                    continue;

                if (!processHandles.TryGetValue(entry.UniqueProcessId, out var processHandle))
                {
                    processHandle = OpenProcess(ProcessDuplicateHandle, false, (uint)entry.UniqueProcessId);
                    processHandles[entry.UniqueProcessId] = processHandle;
                }
                if (processHandle == IntPtr.Zero ||
                    !DuplicateHandle(processHandle, (IntPtr)entry.HandleValue, GetCurrentProcess(), out var duplicate, 0, false, DuplicateSameAccess))
                    continue;

                using var duplicated = new SafeFileHandle(duplicate, ownsHandle: true);
                if (GetFileType(duplicated) != 1 || !TryGetFileId(duplicated, out var fileId) || !fileId.Equals(targetId))
                    continue;

                var pid = checked((int)entry.UniqueProcessId);
                result.TryAdd(pid, CreateProcess(pid));
            }
        }
        finally
        {
            foreach (var handle in processHandles.Values)
                if (handle != IntPtr.Zero) CloseHandle(handle);
        }

        return result.Values.OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static LockingProcess CreateProcess(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return new LockingProcess(pid, process.ProcessName, process.MainWindowTitle, "目录句柄");
        }
        catch
        {
            return new LockingProcess(pid, $"PID {pid}", string.Empty, "目录句柄");
        }
    }

    private static FILE_ID_INFO GetFileId(SafeFileHandle handle)
    {
        if (!TryGetFileId(handle, out var id))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return id;
    }

    private static bool TryGetFileId(SafeFileHandle handle, out FILE_ID_INFO id) =>
        GetFileInformationByHandleEx(handle, 18, out id, (uint)Marshal.SizeOf<FILE_ID_INFO>());

    private static SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX[] GetHandles()
    {
        var size = 1024 * 1024;
        while (true)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(SystemExtendedHandleInformation, buffer, size, out var needed);
                if (status == StatusInfoLengthMismatch)
                {
                    size = Math.Max(size * 2, needed + 64 * 1024);
                    continue;
                }
                if (status != 0)
                    throw new Win32Exception(status, $"系统句柄查询失败 (NTSTATUS 0x{status:X8})。 ");

                var count = checked((int)(nuint)Marshal.ReadIntPtr(buffer));
                var entrySize = Marshal.SizeOf<SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX>();
                var address = IntPtr.Add(buffer, IntPtr.Size * 2);
                var entries = new SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX[count];
                for (var i = 0; i < count; i++)
                    entries[i] = Marshal.PtrToStructure<SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX>(IntPtr.Add(address, i * entrySize));
                return entries;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILE_ID_128 : IEquatable<FILE_ID_128>
    {
        public ulong Low;
        public ulong High;
        public readonly bool Equals(FILE_ID_128 other) => Low == other.Low && High == other.High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILE_ID_INFO : IEquatable<FILE_ID_INFO>
    {
        public ulong VolumeSerialNumber;
        public FILE_ID_128 FileId;
        public readonly bool Equals(FILE_ID_INFO other) => VolumeSerialNumber == other.VolumeSerialNumber && FileId.Equals(other.FileId);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX
    {
        public IntPtr Object;
        public nuint UniqueProcessId;
        public nuint HandleValue;
        public uint GrantedAccess;
        public ushort CreatorBackTraceIndex;
        public ushort ObjectTypeIndex;
        public uint HandleAttributes;
        public uint Reserved;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int informationClass, IntPtr information, int informationLength, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out FILE_ID_INFO info, uint bufferSize);

    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(SafeFileHandle file);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DuplicateHandle(IntPtr sourceProcess, IntPtr sourceHandle, IntPtr targetProcess, out IntPtr targetHandle, uint desiredAccess, bool inheritHandle, uint options);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
