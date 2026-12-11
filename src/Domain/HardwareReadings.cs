namespace WinToolkit.Domain;

public sealed record BatteryReading(string Id,string Name,string Source,uint? Capabilities,
    uint? DesignCapacity,uint? FullCapacity,uint? RemainingCapacity,uint? CycleCount,
    uint? VoltageMilliVolts,uint? DesignVoltageMilliVolts,long? ChargeRate,long? DischargeRate,
    bool? Online,bool? Charging,bool? Discharging,uint? EstimatedPercent)
{
    public bool? RelativeCapacity => Capabilities is { } caps ? (caps & 0x40000000) != 0 : null;
    private static double? Positive(uint? value) => value is > 0 and < uint.MaxValue ? value : null;
    public double? HealthPercent => Positive(DesignCapacity) is { } design && Positive(FullCapacity) is { } full ? full * 100d/design : null;
    public double? WearPercent => HealthPercent is >= 0 and <= 100 ? 100 - HealthPercent.Value : null;
    public double? ChargePercent => RemainingCapacity is < uint.MaxValue && Positive(FullCapacity) is { } full
        ? RemainingCapacity.Value * 100d/full : EstimatedPercent is <= 100 ? EstimatedPercent : null;
    public double? Voltage => Positive(VoltageMilliVolts)/1000d;
    public double? DesignVoltage => Positive(DesignVoltageMilliVolts)/1000d;
    public double? ChargeWatts => RelativeCapacity == false && ChargeRate is >= 0 and < int.MaxValue ? ChargeRate/1000d : null;
    public double? DischargeWatts => RelativeCapacity == false && DischargeRate is >= 0 and < int.MaxValue ? DischargeRate/1000d : null;
    public string CapacityUnit => RelativeCapacity == false ? "mWh" : "relative / unknown";
}

public sealed record HardwareSensor(string Id,string Name,string Hardware,string Type,double? Value,double? Minimum,double? Maximum,string Source)
{
    public string Unit => Type switch
    {
        "Voltage" => "V", "Current" => "A", "Temperature" => "°C", "Power" => "W", "Fan" => "RPM",
        "Clock" => "MHz", "Load" or "Level" => "%", _ => ""
    };
}
public sealed record HardwareSource(string Name,int Count,string? Error);
public sealed record PowerReading(bool? Online,bool? BatteryPresent,int? ChargePercent,bool? Charging,long? RemainingSeconds);
public sealed record HardwareSnapshot(DateTimeOffset Captured,PowerReading Power,BatteryReading[] Batteries,HardwareSensor[] Sensors,HardwareSource[] Sources);
public sealed record HardwarePayload(BatteryReading[] Batteries,HardwareSensor[] Sensors,HardwareSource[] Sources);
