$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore

# Use the shipped styles and an adapter name object, just like the network profile screen.
[xml]$xaml = Get-Content "$PSScriptRoot/../src/Desktop/App.xaml" -Raw
$resources = $xaml.DocumentElement.FirstChild
$dictionary = '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">' + $resources.InnerXml + '</ResourceDictionary>'
$app = New-Object Windows.Application
$app.Resources = [Windows.Markup.XamlReader]::Parse($dictionary)
$box = New-Object Windows.Controls.ComboBox
$box.Style = $app.Resources['AdapterSelector']
$box.Width = 260
$box.Height = 36
$box.DisplayMemberPath = 'Name'
$box.ItemsSource = @([pscustomobject]@{Name='Ethernet'}, [pscustomobject]@{Name='Ethernet 2'})
$box.SelectedIndex = 0
$window = New-Object Windows.Window
$window.SizeToContent = 'WidthAndHeight'
$window.Content = $box
function Refresh-Layout {
    $window.UpdateLayout()
    $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::ApplicationIdle)
}
function Assert-Palette($visual, $background, $foreground) {
    $visual.UpdateLayout()
    $w = [int]$visual.ActualWidth
    $h = [int]$visual.ActualHeight
    if ($w -lt 100 -or $h -lt 10) { throw "Missing rendered control: ${w}x$h" }
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($w,$h,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $bytes = New-Object byte[] ($w*$h*4)
    $bitmap.CopyPixels($bytes,$w*4,0)
    $bg = 0
    $ink = 0
    # Inspect the text region only, excluding the arrow and focus borders.
    for ($y=3; $y -lt $h-3; $y++) {
      for ($x=5; $x -lt 95; $x++) {
        $p = 4*($y*$w+$x)
        foreach ($c in @($background,$foreground)) {
          if ([Math]::Abs($bytes[$p]-$c.B) -lt 24 -and [Math]::Abs($bytes[$p+1]-$c.G) -lt 24 -and [Math]::Abs($bytes[$p+2]-$c.R) -lt 24) {
            if ($c -eq $background) { $bg++ } else { $ink++ }
          }
        }
      }
    }
    if ($bg -lt 50 -or $ink -lt 5) { throw "Adapter text/background missing: background=$bg text=$ink" }
}
try {
    $window.Show()
    foreach ($pair in @(@('#202D40','#EEF5FF'),@('#FFFFFF','#162439'))) {
        $bg = [Windows.Media.ColorConverter]::ConvertFromString($pair[0])
        $fg = [Windows.Media.ColorConverter]::ConvertFromString($pair[1])
        $app.Resources['Card'] = [Windows.Media.SolidColorBrush]::new($bg)
        $app.Resources['Ink'] = [Windows.Media.SolidColorBrush]::new($fg)
        Refresh-Layout
        Assert-Palette $box $bg $fg
        $box.IsDropDownOpen = $true
        Refresh-Layout
        $row = $box.ItemContainerGenerator.ContainerFromIndex(1)
        Assert-Palette $row $bg $fg
        $box.IsDropDownOpen = $false
        Refresh-Layout
    }
} finally { $window.Close() }
