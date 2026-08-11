using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;

namespace MyUnlocker;

public static class MappedPathResolver
{
    public static string Resolve(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;
        path = Path.GetFullPath(path.Trim().Trim('"'));
        if (TargetOperations.Exists(path) || path.Length < 3 || path[1] != ':')
            return path;

        var drive = char.ToUpperInvariant(path[0]) + ":";
        var remoteRoot = GetRemoteRoot(drive);
        return string.IsNullOrWhiteSpace(remoteRoot) ? path : Combine(remoteRoot, path);
    }

    public static string Combine(string remoteRoot, string mappedPath)
    {
        var relativePath = mappedPath.Length > 3 ? mappedPath[3..] : string.Empty;
        return string.IsNullOrEmpty(relativePath)
            ? remoteRoot.TrimEnd('\\')
            : Path.Combine(remoteRoot, relativePath);
    }

    private static string? GetRemoteRoot(string drive)
    {
        var capacity = 512;
        var remoteName = new StringBuilder(capacity);
        var result = WNetGetConnection(drive, remoteName, ref capacity);
        if (result == 234)
        {
            remoteName = new StringBuilder(capacity);
            result = WNetGetConnection(drive, remoteName, ref capacity);
        }
        if (result == 0)
            return remoteName.ToString();

        using var key = Registry.CurrentUser.OpenSubKey($@"Network\{drive[0]}");
        return key?.GetValue("RemotePath") as string;
    }

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);
}
