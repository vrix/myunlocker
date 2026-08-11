using Microsoft.Win32;

namespace MyUnlocker;

public static class ShellIntegration
{
    private const string FileKey = @"Software\Classes\*\shell\MyUnlocker";
    private const string DirectoryKey = @"Software\Classes\Directory\shell\MyUnlocker";

    public static void Register(string executablePath)
    {
        executablePath = Path.GetFullPath(executablePath);
        foreach (var keyPath in new[] { FileKey, DirectoryKey })
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            key.SetValue(string.Empty, "使用 MyUnlocker 查找占用");
            key.SetValue("Icon", executablePath);
            key.SetValue("MultiSelectModel", "Single");
            using var command = key.CreateSubKey("command");
            command.SetValue(string.Empty, BuildCommand(executablePath));
        }
    }

    public static void Unregister()
    {
        Registry.CurrentUser.DeleteSubKeyTree(FileKey, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(DirectoryKey, throwOnMissingSubKey: false);
    }

    public static bool IsRegistered(string executablePath)
    {
        var expected = BuildCommand(Path.GetFullPath(executablePath));
        return new[] { FileKey, DirectoryKey }.All(keyPath =>
        {
            using var command = Registry.CurrentUser.OpenSubKey(keyPath + @"\command");
            return string.Equals(command?.GetValue(string.Empty) as string, expected, StringComparison.OrdinalIgnoreCase);
        });
    }

    public static string BuildCommand(string executablePath) => $"\"{executablePath}\" \"%1\"";
}
