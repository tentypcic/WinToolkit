using System.IO;
using System.Windows;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args is ["--apply-update",var plan])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);
            RunUpdate(plan);
            return;
        }
        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    private async void RunUpdate(string plan)
    {
        try
        {
            if (Path.GetFileName(Environment.ProcessPath) != PortableUpdates.HelperName ||
                Path.GetDirectoryName(Path.GetFullPath(plan)) != Path.GetDirectoryName(Environment.ProcessPath))
                throw new InvalidDataException("Invalid update helper location.");
            await PortableUpdates.ApplyAsync(plan);
            Shutdown(0);
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message,"WinToolkit update / Aktualizacja",MessageBoxButton.OK,MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
