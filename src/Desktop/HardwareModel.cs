using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed record SensorRow(string Title,string Details,string Measurement,string Range);
internal sealed partial class ShellModel
{
    private HardwareSnapshot? hardware;
    public Visibility HardwareVisible => Visible("Hardware");
    public ICommand ReadHardware { get; private set; } = null!;
    public ICommand SaveHardware { get; private set; } = null!;
    public ICommand WindowsBatteryReport { get; private set; } = null!;
    public ICommand OpenSensorMonitor { get; private set; } = null!;
    private static string Number(double? value,string unit = "") => value is { } n && double.IsFinite(n) ? $"{n:N2} {unit}".TrimEnd() : "—";
    private static string Capacity(uint? value,string unit) => value is > 0 and < uint.MaxValue ? $"{value:N0} {unit}" : "—";
    private string YesNo(bool? value) => value == null ? "—" : this[value.Value ? "Yes" : "No"];
    public string HardwareTime => hardware?.Captured.ToLocalTime().ToString("G") ?? "—";
    public string PowerSummary => hardware == null ? "—" :
        $"{this["ExternalPower"]}: {YesNo(hardware.Power.Online)} · {this["BatteryPresent"]}: {YesNo(hardware.Power.BatteryPresent)} · {this["BatteryCharge"]}: {Number(hardware.Power.ChargePercent,"%")}";
    public string BatteryDetails
    {
        get
        {
            if (hardware == null) return this["HardwareEmpty"];
            if (hardware.Batteries.Length == 0) return this[hardware.Power.BatteryPresent == false ? "NoBattery" : "NoBatteryData"];
            return string.Join("\n\n",hardware.Batteries.Select(b =>
            {
                string unit = b.RelativeCapacity == false ? "mWh" : this["DriverUnits"];
                string cycles = b.CycleCount is < uint.MaxValue ? b.CycleCount.Value.ToString(CultureInfo.CurrentCulture) : "—";
                return $"{b.Name} · {b.Source}\n{this["BatteryCharge"]}: {Number(b.ChargePercent,"%")} · {this["BatteryHealth"]}: {Number(b.HealthPercent,"%")} · {this["BatteryWear"]}: {Number(b.WearPercent,"%")}\n" +
                    $"{this["DesignCapacity"]}: {Capacity(b.DesignCapacity,unit)} · {this["FullCapacity"]}: {Capacity(b.FullCapacity,unit)} · {this["Cycles"]}: {cycles}\n" +
                    $"{this["MeasuredBatteryVoltage"]}: {Number(b.Voltage,"V")} · {this["DesignVoltage"]}: {Number(b.DesignVoltage,"V")}\n" +
                    $"{this["Charging"]}: {YesNo(b.Charging)} · {this["Discharging"]}: {YesNo(b.Discharging)} · {this["ChargingPower"]}: {Number(b.ChargeWatts,"W")} · {this["DischargingPower"]}: {Number(b.DischargeWatts,"W")}\n{b.Id}";
            }));
        }
    }
    public SensorRow[] SensorRows => hardware?.Sensors.Select(s => new SensorRow(s.Name,
        $"{s.Hardware} · {s.Type} · {s.Source} · {s.Id}",Number(s.Value,s.Unit),
        $"{this["ProviderRange"]} {Number(s.Minimum,s.Unit)} / {Number(s.Maximum,s.Unit)}")).ToArray() ?? [];
    public string HardwareSources => hardware == null ? "" : string.Join("\n",hardware.Sources.Select(s =>
        $"{s.Name} · {s.Count}" + (s.Error == null ? "" : " · " + s.Error)));
    public Visibility NoSensorValues => hardware != null && !hardware.Sensors.Any(s => s.Value != null) ? Visibility.Visible : Visibility.Collapsed;

    public void ConfigureHardware(Func<bool,string?> choosePath)
    {
        async Task WithHardwareCancellation(Func<CancellationToken,Task> work)
        {
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try { await work(cancel.Token); }
            finally { active = null; Notify(); }
        }
        ReadHardware = new UiCommand(async _ => await Guard(() => WithHardwareCancellation(async token =>
        {
            hardware = await Task.Run(() => HardwareDiagnostics.ReadAsync(token));
            SetStatus("Done");
        })),() => !IsBusy);
        SaveHardware = new UiCommand(async _ => await Guard(async () =>
        {
            if (choosePath(false) is not { } target) { SetStatus("Aborted"); return; }
            var report = HardwareDiagnostics.ToReport(hardware!,typeof(ShellModel).Assembly.GetName().Version!.ToString(3),polish);
            await ComputerReports.SaveAsync(report,target,polish);
            SetStatus("Saved"," · " + target);
        }),() => !IsBusy && hardware != null);
        WindowsBatteryReport = new UiCommand(async _ => await Guard(async () =>
        {
            if (choosePath(true) is not { } target) { SetStatus("Aborted"); return; }
            await WithHardwareCancellation(async token =>
            {
                await HardwareDiagnostics.SaveWindowsBatteryReportAsync(target,token);
                SetStatus("Saved"," · " + target);
            });
        }),() => !IsBusy);
        OpenSensorMonitor = new UiCommand(_ =>
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/latest") { UseShellExecute = true })?.Dispose(); }
            catch (Exception error) { SetStatus("Failed"," · " + error.Message); }
        });
    }
}
