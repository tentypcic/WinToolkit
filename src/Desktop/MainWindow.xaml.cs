using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using WinToolkit.Application;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

public partial class MainWindow : Window
{
    private readonly ShellModel model;
    public MainWindow()
    {
        InitializeComponent();
        model = new(new OperationService(new WindowsRunner()),
            new HistoryStore(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinToolkit", "History")),
            (body, title) => MessageBox.Show(this, body, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes,
            () => { var d = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "WinToolkit-report.json" }; return d.ShowDialog(this) == true ? d.FileName : null; },
            SetTheme, new MaintenanceDialogs(
                title => { var d = new OpenFolderDialog { Title = title }; return d.ShowDialog(this) == true ? d.FolderName : null; },
                title => { var d = new SaveFileDialog { Title = title, Filter = "ZIP (*.zip)|*.zip", FileName = $"WinToolkit-{DateTime.Now:yyyyMMdd-HHmmss}.zip" }; return d.ShowDialog(this) == true ? d.FileName : null; },
                (body, title) => MessageBox.Show(this, body, title, MessageBoxButton.OK, MessageBoxImage.Information),
                title => { var d = new SaveFileDialog { Title = title, Filter = "Text (*.txt)|*.txt", FileName = "Windows-OEM.txt" }; return d.ShowDialog(this) == true ? d.FileName : null; }));
        DataContext = model;
        Loaded += async (_, _) => await model.InitializeAsync();
        Closing += (_, e) => { if (model.IsBusy) { model.RequestCancel(); e.Cancel = true; } };
    }

    private void SetTheme(bool light)
    {
        string[] colors = light ? ["#F2F5FA", "#FFFFFF", "#162439", "#16548B"] : ["#101720", "#202D40", "#EEF5FF", "#64B6FD"];
        string[] keys = ["Ground", "Card", "Ink", "Accent"];
        for (int i = 0; i < keys.Length; i++)
            System.Windows.Application.Current.Resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
    }
}
