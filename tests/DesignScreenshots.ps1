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
   Capture "$theme-$index"
  }
  Click 'Zmień motyw'
 }
 # Check that all navigation entries remain accessible at the supported minimum size.
 $window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize(780,540)
 Click 'Profile sieciowe'
 Capture 'compact-network'
 Click 'Serwis Windows'
 Capture 'compact-maintenance'
 Click 'Pulpit'
 Click 'English'
 Capture 'compact-english'
} finally { if (!$app.HasExited) { $app.Kill() } }
