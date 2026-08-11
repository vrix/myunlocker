namespace MyUnlocker;

public sealed record LockingProcess(int ProcessId, string Name, string ApplicationName, string Type)
{
    public string DisplayName => string.IsNullOrWhiteSpace(ApplicationName) ? Name : ApplicationName;
}
