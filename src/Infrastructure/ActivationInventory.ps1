$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$sources = [System.Collections.Generic.List[object]]::new()
function Read-Licensing([string]$name, [string]$productClass, [string]$serviceClass, [string]$filter, [string]$family) {
    $entries = [System.Collections.Generic.List[object]]::new()
    $errors = [System.Collections.Generic.List[string]]::new()
    $service = $null
    try { $service = Get-CimInstance -ClassName $serviceClass -OperationTimeoutSec 20 | Select-Object -First 1 }
    catch { $errors.Add($_.Exception.Message) }
    try {
        Get-CimInstance -ClassName $productClass -Filter $filter -OperationTimeoutSec 30 | ForEach-Object {
            $row = $_
            $configured = $row.KeyManagementServiceMachine
            $port = $row.KeyManagementServicePort
            if (!$configured -and $service) {
                $configured = $service.KeyManagementServiceMachine
                $port = $service.KeyManagementServicePort
            }
            $discovered = $row.DiscoveredKeyManagementServiceMachineName
            $discoveredPort = $row.DiscoveredKeyManagementServiceMachinePort
            if (!$discovered -and $service) {
                $discovered = $service.DiscoveredKeyManagementServiceMachineName
                $discoveredPort = $service.DiscoveredKeyManagementServiceMachinePort
            }
            $ends = $null
            if ($row.EvaluationEndDate -is [datetime] -and $row.EvaluationEndDate.Year -gt 2000) {
                $ends = $row.EvaluationEndDate.ToUniversalTime().ToString('o')
            }
            $kind = $family
            if (!$kind) {
                $kind = if ($row.ApplicationID -eq '55c92734-d682-4d71-983e-d6ec3f16059f') { 'Windows' } else { 'Office' }
            }
            $entries.Add([pscustomobject]@{
                Product=[string]$row.Name; Family=$kind; Provider=$productClass; Id=[string]$row.ID
                Description=[string]$row.Description; KeyChannel=$row.ProductKeyChannel
                LicenseStatus=[int]$row.LicenseStatus; GraceMinutes=$row.GracePeriodRemaining; EvaluationEnds=$ends
                ConfiguredKms=$configured; ConfiguredPort=$port
                DiscoveredKms=$discovered; DiscoveredPort=$discoveredPort; RenewalMinutes=$row.VLRenewalInterval
            })
        }
    } catch { $errors.Add($_.Exception.Message) }
    $issue = if ($errors.Count -gt 0) { $errors -join '; ' } else { $null }
    $sources.Add([pscustomobject]@{Name=$name;Entries=@($entries.ToArray());Error=$issue})
}
Read-Licensing 'Windows / Office SPP' 'SoftwareLicensingProduct' 'SoftwareLicensingService' "PartialProductKey IS NOT NULL AND (ApplicationID = '55c92734-d682-4d71-983e-d6ec3f16059f' OR ApplicationID = '0ff1ce15-a989-479d-af46-f275c6370663')" ''
Read-Licensing 'Office OSPP' 'OfficeSoftwareProtectionProduct' 'OfficeSoftwareProtectionService' 'PartialProductKey IS NOT NULL' 'Office'
ConvertTo-Json -InputObject @($sources.ToArray()) -Depth 5 -Compress
