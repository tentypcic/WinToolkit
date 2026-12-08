using System.Runtime.Versioning;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed record UsbDevice(string Id, string Name, string? Manufacturer, string? Driver, string? Port)
{
    public string Summary => string.Join(" · ", new[] { Name, Port, Manufacturer, Driver }
        .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()) + Environment.NewLine + Id;
}

public sealed record DeviceChange(bool Added, UsbDevice Device);

public static class UsbInventory
{
    public static DeviceChange[] Compare(IReadOnlyList<UsbDevice> baseline, IReadOnlyList<UsbDevice> current)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        return current.ExceptBy(baseline.Select(x => x.Id), x => x.Id, comparer).Select(x => new DeviceChange(true,x))
            .Concat(baseline.ExceptBy(current.Select(x => x.Id), x => x.Id, comparer).Select(x => new DeviceChange(false,x)))
            .OrderBy(x => x.Device.Name).ToArray();
    }

    [SupportedOSPlatform("windows")]
    public static async Task<UsbDevice[]> ReadAsync(CancellationToken token)
    {
        const string script = """
            $ErrorActionPreference='Stop'
            $drivers=@{}
            Get-CimInstance Win32_PnPSignedDriver | ForEach-Object { if ($_.DeviceID) { $drivers[$_.DeviceID]=$_.DriverVersion } }
            $rows=@(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\*' -or $_.Class -eq 'Ports' } | ForEach-Object {
                $port=if ($_.FriendlyName -match '\((COM\d+)\)') { $Matches[1] }
                [pscustomobject]@{Id=$_.InstanceId; Name=$_.FriendlyName; Manufacturer=$_.Manufacturer; Driver=$drivers[$_.InstanceId]; Port=$port}
            })
            ConvertTo-Json -InputObject $rows -Compress
            """;
        var label = new Label("USB / COM","USB / COM");
        var op = new Operation("hardware.usb",label,label,@"WindowsPowerShell\v1.0\powershell.exe",
            ["-NoProfile","-NonInteractive","-Command",script]);
        var result = await new WindowsRunner().RunAsync(op, token);
        if (result.ExitCode != 0) throw new IOException(result.Error);
        return JsonSerializer.Deserialize<UsbDevice[]>(result.Output) ?? [];
    }
}
