$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$sources = [System.Collections.Generic.List[object]]::new()
$batteries = [System.Collections.Generic.List[object]]::new()
$sensors = [System.Collections.Generic.List[object]]::new()
function Read-Cim([string]$namespace,[string]$class) {
    try {
        $rows = @(Get-CimInstance -Namespace $namespace -ClassName $class -OperationTimeoutSec 3)
        $sources.Add([pscustomobject]@{Name="$namespace/$class";Count=$rows.Count;Error=$null})
        return $rows
    } catch {
        $sources.Add([pscustomobject]@{Name="$namespace/$class";Count=0;Error=$_.Exception.Message})
        return @()
    }
}
function Numeric($value) {
    if ($null -eq $value) { return $null }
    $number = [double]$value
    if ([double]::IsNaN($number) -or [double]::IsInfinity($number)) { return $null }
    return $number
}
function Valid-UInt($value) {
    if ($null -eq $value -or [double]$value -lt 0 -or [double]$value -ge 4294967295) { return $null }
    return [uint32]$value
}
function Single-Match($rows,[string]$key,[string]$property='InstanceName') {
    $matched = @($rows | Where-Object { $_.$property -eq $key })
    if ($matched.Count -eq 1) { return $matched[0] }
    return $null
}
$win32 = @(Read-Cim 'root/cimv2' 'Win32_Battery')
$static = @(Read-Cim 'root/wmi' 'BatteryStaticData' | Where-Object { $_.Active -ne $false })
$full = @(Read-Cim 'root/wmi' 'BatteryFullChargedCapacity' | Where-Object { $_.Active -ne $false })
$status = @(Read-Cim 'root/wmi' 'BatteryStatus' | Where-Object { $_.Active -ne $false })
$cycles = @(Read-Cim 'root/wmi' 'BatteryCycleCount' | Where-Object { $_.Active -ne $false })
$keys = @(@($static)+@($full)+@($status)+@($cycles) | ForEach-Object { $_.InstanceName } | Where-Object { $_ } | Sort-Object -Unique)
$usedWin32 = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($key in $keys) {
    $info = Single-Match $static $key
    $capacity = Single-Match $full $key
    $state = Single-Match $status $key
    $cycle = Single-Match $cycles $key
    $deviceId = $key -replace '_\d+$',''
    $legacy = Single-Match $win32 $deviceId 'PNPDeviceID'
    if (!$legacy) { $legacy = Single-Match $win32 $deviceId 'DeviceID' }
    if ($legacy) { $usedWin32.Add([string]$legacy.DeviceID) | Out-Null }
    $name = if ($info.DeviceName) { [string]$info.DeviceName } elseif ($legacy.Name) { [string]$legacy.Name } else { $key }
    $batteries.Add([pscustomobject]@{
        Id=$key;Name=$name;Source='root/wmi';Capabilities=(Valid-UInt $info.Capabilities)
        DesignCapacity=(Valid-UInt $info.DesignedCapacity);FullCapacity=(Valid-UInt $capacity.FullChargedCapacity)
        RemainingCapacity=(Valid-UInt $state.RemainingCapacity);CycleCount=(Valid-UInt $cycle.CycleCount)
        VoltageMilliVolts=(Valid-UInt $state.Voltage);DesignVoltageMilliVolts=(Valid-UInt $legacy.DesignVoltage)
        ChargeRate=$state.ChargeRate;DischargeRate=$state.DischargeRate;Online=$state.PowerOnline
        Charging=$state.Charging;Discharging=$state.Discharging;EstimatedPercent=(Valid-UInt $legacy.EstimatedChargeRemaining)
    })
}
foreach ($entry in $win32) {
    if ($usedWin32.Contains([string]$entry.DeviceID)) { continue }
    $batteries.Add([pscustomobject]@{
        Id=[string]$entry.DeviceID;Name=[string]$entry.Name;Source='Win32_Battery';Capabilities=0
        DesignCapacity=(Valid-UInt $entry.DesignCapacity);FullCapacity=(Valid-UInt $entry.FullChargeCapacity)
        RemainingCapacity=$null;CycleCount=$null;VoltageMilliVolts=$null;DesignVoltageMilliVolts=(Valid-UInt $entry.DesignVoltage)
        ChargeRate=$null;DischargeRate=$null;Online=$null;Charging=$null;Discharging=$null
        EstimatedPercent=(Valid-UInt $entry.EstimatedChargeRemaining)
    })
}
foreach ($namespace in @('root/LibreHardwareMonitor','root/OpenHardwareMonitor')) {
    $hardware = @(Read-Cim $namespace 'Hardware')
    $readings = @(Read-Cim $namespace 'Sensor')
    foreach ($row in $readings) {
        if ($row.SensorType -notin @('Voltage','Current','Temperature','Power','Fan','Clock','Load','Level')) { continue }
        $parent = Single-Match $hardware ([string]$row.Parent) 'Identifier'
        $device = if ($parent.Name) { [string]$parent.Name } else { [string]$row.Parent }
        $sensors.Add([pscustomobject]@{Id=[string]$row.Identifier;Name=[string]$row.Name;Hardware=$device;Type=[string]$row.SensorType
            Value=(Numeric $row.Value);Minimum=(Numeric $row.Min);Maximum=(Numeric $row.Max);Source=$namespace})
    }
}
$zones = @(Read-Cim 'root/wmi' 'MSAcpi_ThermalZoneTemperature')
foreach ($zone in $zones) {
    $value = if ($zone.CurrentTemperature -gt 0 -and $zone.CurrentTemperature -lt 4294967295) { [double]$zone.CurrentTemperature/10 - 273.15 } else { $null }
    $sensors.Add([pscustomobject]@{Id=[string]$zone.InstanceName;Name=[string]$zone.InstanceName;Hardware='ACPI thermal zone';Type='Temperature';Value=$value;Minimum=$null;Maximum=$null;Source='root/wmi'})
}
$paths = @((Join-Path ([Environment]::SystemDirectory) 'nvidia-smi.exe'),(Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'NVIDIA Corporation\NVSMI\nvidia-smi.exe'))
$smi = $paths | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if ($smi) {
    try {
        $csv = & $smi '--query-gpu=index,name,temperature.gpu,utilization.gpu,power.draw,clocks.current.graphics' '--format=csv,noheader,nounits' 2>&1
        if ($LASTEXITCODE -ne 0) { throw ($csv -join ' ') }
        $gpus = @($csv | ConvertFrom-Csv -Header 'Index','Name','Temperature','Load','Power','Clock')
        foreach ($gpu in $gpus) {
            foreach ($type in @('Temperature','Load','Power','Clock')) {
                $number = 0.0
                $value = if ([double]::TryParse(([string]$gpu.$type).Trim(),[Globalization.NumberStyles]::Float,[Globalization.CultureInfo]::InvariantCulture,[ref]$number)) { Numeric $number } else { $null }
                $sensors.Add([pscustomobject]@{Id="nvidia/$($gpu.Index.Trim())/$type";Name=$type;Hardware=$gpu.Name.Trim();Type=$type;Value=$value;Minimum=$null;Maximum=$null;Source='NVIDIA driver / nvidia-smi'})
            }
        }
        $sources.Add([pscustomobject]@{Name='NVIDIA driver / nvidia-smi';Count=$gpus.Count;Error=$null})
    } catch { $sources.Add([pscustomobject]@{Name='NVIDIA driver / nvidia-smi';Count=0;Error=$_.Exception.Message}) }
} else { $sources.Add([pscustomobject]@{Name='NVIDIA driver / nvidia-smi';Count=0;Error='The NVIDIA diagnostic tool is unavailable.'}) }
ConvertTo-Json -InputObject ([pscustomobject]@{Batteries=@($batteries.ToArray());Sensors=@($sensors.ToArray());Sources=@($sources.ToArray())}) -Depth 6 -Compress
