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
$box.ItemsSource = @([IO.FileInfo]::new('Ethernet'), [IO.FileInfo]::new('Ethernet 2'))
$box.SelectedIndex = 0
$window = New-Object Windows.Window
$window.SizeToContent = 'WidthAndHeight'
$panel = New-Object Windows.Controls.StackPanel
$list = New-Object Windows.Controls.ListBox
$list.ItemsSource = @('Profiles','History')
$list.SelectedIndex = 0
$panel.Children.Add($box) | Out-Null
$panel.Children.Add($list) | Out-Null
$primary = New-Object Windows.Controls.Button
$primary.Style = $app.Resources['Primary']
$primary.Content = 'Run'
$panel.Children.Add($primary) | Out-Null
$window.Content = $panel
function Refresh-Layout {
    $window.UpdateLayout()
    $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::ApplicationIdle)
}
function Find-Text($visual, $caption) {
    if ($visual -is [Windows.Controls.TextBlock] -and $visual.Text -eq $caption) { return $visual }
    $count = [Windows.Media.VisualTreeHelper]::GetChildrenCount($visual)
    for ($i=0; $i -lt $count; $i++) {
        $found = Find-Text ([Windows.Media.VisualTreeHelper]::GetChild($visual,$i)) $caption
        if ($found) { return $found }
    }
}
function Assert-Palette($visual, $part, $caption, $background, $foreground) {
    $panel = $visual.Template.FindName($part, $visual)
    $text = Find-Text $visual $caption
    if (!$text -or $text.ActualWidth -le 0 -or $text.ActualHeight -le 0) { throw "Missing displayed caption $caption in $part" }
    if ($panel.Background.Color -ne $background -or $text.Foreground.Color -ne $foreground) {
        throw "$part ($caption): expected $background / $foreground, actual $($panel.Background) / $($text.Foreground)"
    }
}
try {
    $window.Show()
    foreach ($pair in @(@('#182537','#EDF3FC'),@('#FFFFFF','#17263B'))) {
        $bg = [Windows.Media.ColorConverter]::ConvertFromString($pair[0])
        $fg = [Windows.Media.ColorConverter]::ConvertFromString($pair[1])
        $app.Resources['Card'] = [Windows.Media.SolidColorBrush]::new($bg)
        $app.Resources['Ink'] = [Windows.Media.SolidColorBrush]::new($fg)
        $ground = if ($pair[0] -eq '#FFFFFF') { '#F3F6FB' } else { '#0B1220' }
        $app.Resources['Ground'] = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($ground))
        $accent = if ($pair[0] -eq '#FFFFFF') { '#175FA8' } else { '#79BEFF' }
        $accentInk = if ($pair[0] -eq '#FFFFFF') { '#FFFFFF' } else { '#081B2E' }
        $app.Resources['Accent'] = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($accent))
        $app.Resources['AccentInk'] = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($accentInk))
        Refresh-Layout
        Assert-Palette $primary 'Box' 'Run' $app.Resources['Accent'].Color $app.Resources['AccentInk'].Color
        $selected = $list.ItemContainerGenerator.ContainerFromIndex(0)
        Assert-Palette $selected 'Row' 'Profiles' $app.Resources['Ground'].Color $fg
        $other = $list.ItemContainerGenerator.ContainerFromIndex(1)
        if ((Find-Text $other 'History').Foreground.Color -ne $fg -or $list.Background.Color -ne $bg) { throw 'Unselected list row contrast' }
        Assert-Palette $box 'Field' 'Ethernet' $bg $fg
        $box.IsDropDownOpen = $true
        Refresh-Layout
        Assert-Palette ($box.ItemContainerGenerator.ContainerFromIndex(0)) 'Row' 'Ethernet' $app.Resources['Ground'].Color $fg
        $row = $box.ItemContainerGenerator.ContainerFromIndex(1)
        Assert-Palette $row 'Row' 'Ethernet 2' $bg $fg
        $box.IsDropDownOpen = $false
        Refresh-Layout
    }
} finally { $window.Close() }
