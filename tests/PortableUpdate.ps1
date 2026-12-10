$ErrorActionPreference = 'Stop'
$root = Join-Path $env:RUNNER_TEMP ('WinToolkit-update-' + [guid]::NewGuid().ToString('N'))
$staging = Join-Path $root '.WinToolkit-update-test'
New-Item $staging -ItemType Directory -Force | Out-Null
$helper = $null
$updated = $null
try {
    $exe = Join-Path $root 'WinToolkit.exe'
    $candidate = Join-Path $staging 'WinToolkit.exe'
    $helperPath = Join-Path $staging 'WinToolkit.UpdateHelper.exe'
    Copy-Item ./portable/WinToolkit.exe $exe
    Copy-Item ./portable/WinToolkit.exe $candidate
    Copy-Item ./portable/WinToolkit.exe $helperPath
    $hash = (Get-FileHash $candidate -Algorithm SHA256).Hash
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($candidate).FileVersion
    $plan = Join-Path $staging 'update.json'
    $backup = $exe + '.previous.exe'
    @{ParentPid=[int]::MaxValue; ParentStartedUtcTicks=0; Destination=$exe; Candidate=$candidate; Backup=$backup; ExpectedSha256=$hash; Version=$version} |
        ConvertTo-Json | Set-Content $plan -Encoding utf8
    $helper = Start-Process $helperPath -ArgumentList @('--apply-update', ('"' + $plan + '"')) -PassThru
    if (!$helper.WaitForExit(60000)) { throw 'Update helper timed out' }
    if ($helper.ExitCode -ne 0) {
        Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='.NET Runtime'} -MaxEvents 1 -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Message
        throw "Update helper failed ($($helper.ExitCode))"
    }
    if (!(Test-Path $backup) -or (Get-FileHash $backup).Hash -ne $hash) { throw 'Original EXE backup is missing or changed' }
    if ((Get-FileHash $exe).Hash -ne $hash -or (Test-Path $candidate)) { throw 'Candidate did not replace the executable' }
    $result = Get-Content (Join-Path $staging 'result.json') -Raw | ConvertFrom-Json
    $updated = Get-Process -Id $result.processId
    $ready = $false
    for ($i=0; $i -lt 30; $i++) {
        $updated.Refresh()
        if ($updated.HasExited) { throw 'Updated app exited unexpectedly' }
        if ($updated.MainWindowHandle -ne 0) { $ready=$true;break }
        Start-Sleep -Milliseconds 500
    }
    if (!$ready) { throw 'Updated app did not show a window' }
} finally {
    if ($updated -and !$updated.HasExited) { $updated.Kill(); $updated.WaitForExit() }
    if ($helper -and !$helper.HasExited) { $helper.Kill(); $helper.WaitForExit() }
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
