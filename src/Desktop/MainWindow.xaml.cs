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
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        model = new(new OperationService(new WindowsRunner()),
            new HistoryStore(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinToolkit", "History")),
            ShowConfirmation,
            () => { var d = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "WinToolkit-report.json" }; return d.ShowDialog(this) == true ? d.FileName : null; },
            SetTheme, new MaintenanceDialogs(
                title => { var d = new OpenFolderDialog { Title = title }; return d.ShowDialog(this) == true ? d.FolderName : null; },
                title => { var d = new SaveFileDialog { Title = title, Filter = "ZIP (*.zip)|*.zip", FileName = $"WinToolkit-{DateTime.Now:yyyyMMdd-HHmmss}.zip" }; return d.ShowDialog(this) == true ? d.FileName : null; },
                (body, title) => MessageBox.Show(this, body, title, MessageBoxButton.OK, MessageBoxImage.Information),
                title => { var d = new SaveFileDialog { Title = title, Filter = "Text (*.txt)|*.txt", FileName = "Windows-OEM.txt" }; return d.ShowDialog(this) == true ? d.FileName : null; }));
        model.ConfigureReports(benchmarks =>
        {
            var dialog = new SaveFileDialog
            {
                Title = model[benchmarks ? "SaveBenchmarks" : "SaveComputerReport"],
                Filter = "HTML (*.html)|*.html|JSON (*.json)|*.json",
                DefaultExt = ".html",
                FileName = $"WinToolkit-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmmss}" + (benchmarks ? "-performance" : "")
            };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        });
        model.ConfigurePerformance(() =>
        {
            var dialog = new OpenFileDialog { Filter = "WinToolkit performance JSON (*.json)|*.json", CheckFileExists = true };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        });
        model.ConfigureActivation(() =>
        {
            var dialog = new SaveFileDialog
            {
                Title = model["SaveActivation"], Filter = "HTML (*.html)|*.html|JSON (*.json)|*.json", DefaultExt = ".html",
                FileName = $"WinToolkit-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmmss}-activation"
            };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        });
        model.ConfigureUpdates(() => UpdateToken.Password,
            name =>
            {
                var dialog = new SaveFileDialog { Filter = "ZIP (*.zip)|*.zip",FileName = name,DefaultExt = ".zip" };
                return dialog.ShowDialog(this) == true ? dialog.FileName : null;
            }, () => System.Windows.Application.Current.Shutdown());
        model.ConfigureHardware(history =>
        {
            var dialog = new SaveFileDialog
            {
                Title = model[history ? "WindowsBatteryReport" : "SaveHardware"],
                Filter = history ? "HTML (*.html)|*.html" : "HTML (*.html)|*.html|JSON (*.json)|*.json",DefaultExt = ".html",
                FileName = $"WinToolkit-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmmss}-" + (history ? "battery-history" : "hardware")
            };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        });
        var monitor = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        monitor.Tick += (_, _) => model.SamplePerformance();
        Loaded += (_, _) => monitor.Start();
        Closed += (_, _) => { monitor.Stop(); model.DisposePerformance(); };
        DataContext = model;
        Loaded += async (_, _) => await model.InitializeAsync();
        Closing += (_, e) => { if (model.IsBusy) { model.RequestCancel(); e.Cancel = true; } };
    }

    private bool ShowConfirmation(string body,string title) =>
        ConfirmationDialog.Ask(this,body,title,model["ConfirmProceed"],model["Cancel"]);

    private void OpenSearch(object sender, RoutedEventArgs e)
    {
        if (model.IsBusy) return;
        model.ShowPalette(true);
        PaletteRows.SelectedIndex = 0;
        PaletteQuery.Focus();
    }

    private void SelectFirstMatch(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (PaletteQuery.IsKeyboardFocused && PaletteRows.SelectedIndex < 0 && PaletteRows.Items.Count > 0)
            PaletteRows.SelectedIndex = 0;
    }

    private void CloseSearch(object sender, RoutedEventArgs e) => model.ShowPalette(false);

    private void RunSearchResult(object sender, RoutedEventArgs e)
    {
        if (model.PerformAction.CanExecute(null))
            model.PerformAction.Execute(PaletteRows.SelectedItem ?? PaletteRows.Items.Cast<object>().FirstOrDefault());
    }

    private void OnWindowKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
        { OpenSearch(sender,e); e.Handled = true; }
        else if (model.PaletteVisible == Visibility.Visible)
        {
            if (e.Key == System.Windows.Input.Key.Escape) { CloseSearch(sender,e); e.Handled = true; }
            if (e.Key == System.Windows.Input.Key.Enter && (PaletteQuery.IsKeyboardFocused || PaletteRows.IsKeyboardFocusWithin))
            { RunSearchResult(sender,e); e.Handled = true; }
            if (e.Key == System.Windows.Input.Key.Down && PaletteQuery.IsKeyboardFocused && PaletteRows.Items.Count > 0)
            { PaletteRows.SelectedIndex = 0; PaletteRows.UpdateLayout(); (PaletteRows.ItemContainerGenerator.ContainerFromIndex(0) as UIElement)?.Focus(); e.Handled = true; }
        }
    }

    private void SetTheme(bool light)
    {
        string[] colors = light
            ? ["#F3F6FB", "#FFFFFF", "#17263B", "#175FA8", "#53647A", "#D3DDE9", "#E9EFF7", "#FFFFFF", "#925500"]
            : ["#0B1220", "#182537", "#EDF3FC", "#79BEFF", "#A9B6C8", "#304056", "#111C2B", "#081B2E", "#F4BA5A"];
        string[] keys = ["Ground", "Card", "Ink", "Accent", "Muted", "Stroke", "Sidebar", "AccentInk", "Warning"];
        for (int i = 0; i < keys.Length; i++)
            System.Windows.Application.Current.Resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
    }
}
