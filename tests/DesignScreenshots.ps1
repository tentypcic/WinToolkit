$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WindowCapture {
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; }
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
}
'@
New-Item screenshots -ItemType Directory -Force | Out-Null
$app = Start-Process ./portable/WinToolkit.exe -PassThru
try {
 for ($i=0; $i -lt 60; $i++) {
  Start-Sleep -Seconds 1
  $app.Refresh()
  if ($app.HasExited) { throw 'Application exited during design check' }
  if ($app.MainWindowHandle -ne 0) { break }
 }
 $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 function Button($name) {
  $condition = [Windows.Automation.AndCondition]::new(
   [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name),
   [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::Button))
  $result = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
  if (!$result) { throw "Missing button $name" }
  return $result
 }
 function Click($name) { (Button $name).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 350 }
 function Select-PerformanceTab($name) {
  $condition = [Windows.Automation.AndCondition]::new(
   [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name),
   [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::TabItem))
  $tab = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
  if (!$tab) { throw "Missing performance tab $name" }
  $tab.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
  Start-Sleep -Milliseconds 400
 }
 function Capture($name) {
  $rect = [WindowCapture+RECT]::new()
  [WindowCapture]::GetWindowRect($app.MainWindowHandle,[ref]$rect) | Out-Null
  $bitmap = [Drawing.Bitmap]::new($rect.Right-$rect.Left,$rect.Bottom-$rect.Top)
  $graphics = [Drawing.Graphics]::FromImage($bitmap)
  $dc = $graphics.GetHdc()
  try { if (![WindowCapture]::PrintWindow($app.MainWindowHandle,$dc,2)) { throw 'Window capture failed' } }
  finally { $graphics.ReleaseHdc($dc); $graphics.Dispose() }
  try { $bitmap.Save((Join-Path $PWD "screenshots/$name.png"),[Drawing.Imaging.ImageFormat]::Png) }
  finally { $bitmap.Dispose() }
 }
 $pages = @('Pulpit','Biblioteka poleceń','Skróty Windows','Serwis Windows','Profile sieciowe','USB i porty COM','Aktywacja i licencje','Bateria i czujniki','Raport komputera','Wydajność','Aktualizacje programu')
 foreach ($theme in 'dark','light') {
  foreach ($index in 0..($pages.Count-1)) {
   Click $pages[$index]
   if ($pages[$index] -eq 'Wydajność') {
    Start-Sleep -Milliseconds 4500
    Select-PerformanceTab 'Monitoring'
   }
   Capture "$theme-$index"
   if ($pages[$index] -eq 'Wydajność') {
    foreach ($tab in 'CPU i RAM','Dysk','Sieć','Wyniki') {
     Select-PerformanceTab $tab
     Capture "$theme-performance-$tab"
    }
    Select-PerformanceTab 'CPU i RAM'
    Click 'Test pamięci · 5 s'
    $done = $false
    for ($i=0; $i -lt 50; $i++) {
     Start-Sleep -Milliseconds 250
     $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'Zapisz wyniki testów')
     $save = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
     if ($save -and $save.Current.IsEnabled) { $done = $true; break }
    }
    if (!$done) { throw 'Performance result was not shown' }
    Click 'Ustaw wybrany jako odniesienie'
    Capture "$theme-performance-results"
   }
  }
  $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'ThemeToggle')
  $toggle = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$id)
  $expected = if ($theme -eq 'dark') { 'Jasny motyw' } else { 'Ciemny motyw' }
  if (!$toggle -or $toggle.Current.Name -ne $expected) { throw 'Incorrect target theme label' }
  $toggle.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  Start-Sleep -Milliseconds 350
 }
 # Check that all navigation entries remain accessible at the supported minimum size.
 $window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize(780,540)
 Click 'Profile sieciowe'
 Capture 'compact-network'
 Click 'Serwis Windows'
 Capture 'compact-maintenance'
 Click 'Pulpit'
 Click 'English'
 if (!(Button 'Light theme')) { throw 'Theme action did not translate to English' }
 $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'SystemDriveUsage')
 $driveBar = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$id)
 if (!$driveBar) { throw 'System drive usage bar is missing' }
 $usage = $driveBar.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).Current.Value
 if ($usage -le 0 -or $usage -gt 100) { throw "Invalid system drive usage: $usage" }
 foreach ($field in 'SystemDriveFree','SystemDriveCapacity') {
  $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,$field)
  $text = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$id)
  if (!$text -or $text.Current.Name -notmatch 'GiB') { throw "Missing capacity information: $field" }
 }
 Capture 'compact-english'
 Click 'Light theme'
 if (!(Button 'Dark theme')) { throw 'English theme label did not update after switching' }
 Capture 'compact-english-light'
 Click 'Performance'
 Select-PerformanceTab 'Monitor'
 Start-Sleep -Milliseconds 2500
 Capture 'compact-performance-monitor'
 Select-PerformanceTab 'Network'
 Capture 'compact-performance-network'
 Select-PerformanceTab 'Results'
 Capture 'compact-performance-results' 
} finally { if (!$app.HasExited) { $app.Kill() } }
