$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$sections = [System.Collections.Generic.List[object]]::new()
function Capture([string]$id, [scriptblock]$read) {
    $rows = [System.Collections.Generic.List[object]]::new()
    $issue = $null
    try { & $read | ForEach-Object { if ($null -ne $_) { $rows.Add($_) } } }
    catch { $issue = $_.Exception.Message }
    $sections.Add([pscustomobject]@{ Id=$id; Rows=@($rows.ToArray()); Error=$issue })
}
if ($includeHardware) {
    Capture 'system' { Get-CimInstance Win32_ComputerSystem | Select-Object Manufacturer,Model,TotalPhysicalMemory,NumberOfLogicalProcessors }
    Capture 'windows' { Get-CimInstance Win32_OperatingSystem | Select-Object Caption,Version,BuildNumber,OSArchitecture,@{n='LastBootUtc';e={$_.LastBootUpTime.ToUniversalTime().ToString('o')}} }
    Capture 'board' { Get-CimInstance Win32_BaseBoard | Select-Object Manufacturer,Product,Version }
    Capture 'bios' { Get-CimInstance Win32_BIOS | Select-Object Manufacturer,SMBIOSBIOSVersion,@{n='ReleaseDate';e={if ($_.ReleaseDate) {$_.ReleaseDate.ToString('yyyy-MM-dd')}}} }
    Capture 'cpu' { Get-CimInstance Win32_Processor | Select-Object Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed }
    Capture 'ram' { Get-CimInstance Win32_PhysicalMemory | Select-Object DeviceLocator,Manufacturer,PartNumber,Capacity,Speed,ConfiguredClockSpeed }
    Capture 'gpu' { Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion,VideoModeDescription }
    Capture 'disks' { Get-CimInstance Win32_DiskDrive | Select-Object Index,Model,Size,InterfaceType,MediaType }
    Capture 'network' { Get-CimInstance Win32_NetworkAdapter -Filter 'PhysicalAdapter = True' | Select-Object Name,NetConnectionID,MACAddress,NetEnabled,Speed }
}
if ($includeDrivers) {
    Capture 'drivers' { Get-CimInstance Win32_PnPSignedDriver | Select-Object DeviceName,DeviceID,Manufacturer,DriverProviderName,DriverVersion,@{n='DriverDate';e={if ($_.DriverDate) {$_.DriverDate.ToString('yyyy-MM-dd')}}},InfName,IsSigned | Sort-Object DeviceName }
}
if ($includePrograms) {
    foreach ($hive in @([Microsoft.Win32.RegistryHive]::LocalMachine,[Microsoft.Win32.RegistryHive]::CurrentUser)) {
        foreach ($view in @([Microsoft.Win32.RegistryView]::Registry64,[Microsoft.Win32.RegistryView]::Registry32)) {
            $h = $hive; $v = $view
            Capture ('programs-' + $h + '-' + $v) {
                $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($h,$v)
                try {
                    $key = $base.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall')
                    if ($key) {
                        try {
                            foreach ($sub in $key.GetSubKeyNames()) {
                                $entry = $key.OpenSubKey($sub)
                                if (!$entry) { continue }
                                try {
                                    $name = $entry.GetValue('DisplayName')
                                    if ($name) {
                                        [pscustomobject]@{Name=[string]$name; Version=[string]$entry.GetValue('DisplayVersion'); Publisher=[string]$entry.GetValue('Publisher'); Scope=[string]$h; RegistryView=[string]$v}
                                    }
                                } finally { $entry.Dispose() }
                            }
                        } finally { $key.Dispose() }
                    }
                } finally { $base.Dispose() }
            }
        }
    }
    Capture 'store' { Get-AppxPackage | Select-Object Name,@{n='Version';e={$_.Version.ToString()}},Publisher,Architecture | Sort-Object Name }
}
ConvertTo-Json -InputObject @($sections.ToArray()) -Depth 5 -Compress
