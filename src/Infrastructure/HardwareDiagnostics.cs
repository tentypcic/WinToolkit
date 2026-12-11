using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class HardwareDiagnostics
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus,BatteryFlag,BatteryLifePercent,SystemStatusFlag;
        public uint BatteryLifeTime,BatteryFullLifeTime;
    }
    [DllImport("kernel32",SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [SupportedOSPlatform("windows")]
    public static PowerReading ReadPower()
    {
        if (!GetSystemPowerStatus(out var p)) throw new Win32Exception(Marshal.GetLastWin32Error());
        bool? present = p.BatteryFlag == 255 ? null : (p.BatteryFlag & 128) == 0;
        return new(p.AcLineStatus is 0 or 1 ? p.AcLineStatus == 1 : null,present,
            p.BatteryLifePercent <= 100 && present != false ? p.BatteryLifePercent : null,
            present == true ? (p.BatteryFlag & 8) != 0 : null,
            p.BatteryLifeTime != uint.MaxValue && present != false ? p.BatteryLifeTime : null);
    }

    [SupportedOSPlatform("windows")]
    public static async Task<HardwareSnapshot> ReadAsync(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            using var resource = typeof(HardwareDiagnostics).Assembly.GetManifestResourceStream("WinToolkit.Infrastructure.HardwareInventory.ps1")
                ?? throw new InvalidOperationException("Missing hardware script.");
            using var reader = new StreamReader(resource);
            string script = await reader.ReadToEndAsync(limit.Token);
            var label = new Label("Bateria i czujniki","Battery and sensors");
            var result = await new WindowsRunner(4 * 1024 * 1024,utf8: true).RunAsync(new Operation("hardware.sensors",label,label,
                @"WindowsPowerShell\v1.0\powershell.exe",["-NoProfile","-NonInteractive","-EncodedCommand",
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script))]),limit.Token);
            if (result.ExitCode != 0) throw new IOException(result.Error);
            if (result.Output.TrimEnd().EndsWith("[…]",StringComparison.Ordinal)) throw new InvalidDataException("Hardware response exceeds 4 MiB.");
            var data = JsonSerializer.Deserialize<HardwarePayload>(result.Output) ?? throw new InvalidDataException("Empty hardware response.");
            PowerReading power = new(null,null,null,null,null);
            HardwareSource source;
            try { power = ReadPower(); source = new("GetSystemPowerStatus",1,null); }
            catch (Win32Exception error) { source = new("GetSystemPowerStatus",0,error.Message); }
            return new(DateTimeOffset.UtcNow,power,data.Batteries,data.Sensors,data.Sources.Append(source).ToArray());
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        { throw new IOException("Hardware collection exceeded 45 seconds. Try refreshing again."); }
    }

    [SupportedOSPlatform("windows")]
    public static async Task SaveWindowsBatteryReportAsync(string destination,CancellationToken token)
    {
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".html";
        try
        {
            var label = new Label("Historia baterii Windows","Windows battery history");
            var result = await new WindowsRunner().RunAsync(new Operation("hardware.battery-report",label,label,"powercfg.exe",
                ["/batteryreport","/output",temp]),token);
            if (result.ExitCode != 0) throw new IOException($"{result.ExitCode}: {result.Output} {result.Error}");
            if (!File.Exists(temp) || new FileInfo(temp).Length == 0) throw new IOException("Windows did not create a battery report.");
            token.ThrowIfCancellationRequested();
            File.Move(temp,destination,true);
        }
        finally { File.Delete(temp); }
    }

    public static ComputerReport ToReport(HardwareSnapshot snapshot,string version,bool polish)
    {
        string L(string pl,string en) => polish ? pl : en;
        ReportSection Section<T>(string id,IEnumerable<T> rows) => new("hardware-" + id,rows.Select(x => JsonSerializer.SerializeToElement(x)).ToArray(),null);
        var batteries = snapshot.Batteries.Select(b => new
        {
            b.Id,b.Name,b.Source,b.Capabilities,b.CapacityUnit,b.DesignCapacity,b.FullCapacity,b.RemainingCapacity,
            b.HealthPercent,b.WearPercent,b.ChargePercent,b.CycleCount,MeasuredBatteryVoltageV = b.Voltage,DesignVoltageV = b.DesignVoltage,
            b.ChargeWatts,b.DischargeWatts,b.Online,b.Charging,b.Discharging
        });
        return new(1,Environment.MachineName,Environment.UserName,version,snapshot.Captured,snapshot.Captured,
        [Section("notes",new[]{new
        {
            Scope = L("Odczyt baterii i telemetrii z dostępnych źródeł. Napięcie baterii i napięcie projektowe są osobnymi polami. Cykl 0 może oznaczać brak wsparcia licznika.",
                "Battery and telemetry from available sources. Measured battery voltage and design voltage are separate fields. A cycle count of zero can mean an unsupported counter."),
            Interpretation = L("Kondycja to stosunek pojemności pełnego naładowania do projektowej. Zużycie jest szacunkiem według sterownika. Jednostki względne nie są przeliczane na mWh ani W. Nazwy i skale czujników określa ich źródło. Pomiary zasilacza i jakości napięć wymagają odpowiedniego przyrządu.",
                "Health is full-charge capacity divided by design capacity. Wear is a driver-based estimate. Relative units are not converted to mWh or W. Sensor names and scales come from their provider. Power-supply and voltage-quality measurements require suitable measuring equipment.")
        }}),Section("power",new[]{snapshot.Power}),Section("batteries",batteries),Section("sensors",snapshot.Sensors),Section("sources",snapshot.Sources)]);
    }
}
