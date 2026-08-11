namespace MyUnlocker;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (HandleScanCoordinator.TryRunWorkerCommand(args, out var workerExitCode))
        {
            Environment.ExitCode = workerExitCode;
            return;
        }
        if (ElevatedOperations.TryRunCommand(args, out var elevatedExitCode))
        {
            Environment.ExitCode = elevatedExitCode;
            return;
        }

        ApplicationConfiguration.Initialize();
        if (args is ["--register-context-menu"])
        {
            ShellIntegration.Register(Environment.ProcessPath!);
            return;
        }
        if (args is ["--unregister-context-menu"])
        {
            ShellIntegration.Unregister();
            return;
        }
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
