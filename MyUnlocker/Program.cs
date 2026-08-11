namespace MyUnlocker;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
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
