using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace WinToolkit.Desktop;

internal sealed class ConfirmationDialog : Window
{
    private ConfirmationDialog(Window owner,string body,string title,string allow,string decline)
    {
        Owner = owner; Title = title; Icon = owner.Icon;
        Width = Math.Min(560,Math.Max(320,owner.ActualWidth-40));
        MaxHeight = Math.Max(320,Math.Min(owner.ActualHeight-30,SystemParameters.WorkArea.Height-30));
        SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false; FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        SetResourceReference(BackgroundProperty,"Ground");
        SetResourceReference(ForegroundProperty,"Ink");
        AutomationProperties.SetAutomationId(this,"OperationConfirmation");
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock { Text = title,FontSize = 20,FontWeight = FontWeights.SemiBold,Margin = new Thickness(0,0,0,14) });
        panel.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = Math.Clamp(owner.ActualHeight-220,120,360),
            Content = new TextBlock { Text = body,TextWrapping = TextWrapping.Wrap }
        });
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,18,0,0) };
        var cancel = new Button { Content = decline,IsDefault = true,IsCancel = true,MinWidth = 100 };
        AutomationProperties.SetAutomationId(cancel,"ConfirmDecline");
        cancel.Click += (_,_) => DialogResult = false;
        var proceed = new Button { Content = allow,MinWidth = 100,Style = (Style)System.Windows.Application.Current.Resources["Primary"] };
        AutomationProperties.SetAutomationId(proceed,"ConfirmProceed");
        proceed.Click += (_,_) => DialogResult = true;
        actions.Children.Add(cancel); actions.Children.Add(proceed); panel.Children.Add(actions); Content = panel;
        Loaded += (_,_) => cancel.Focus();
    }

    public static bool Ask(Window owner,string body,string title,string allow,string decline) =>
        new ConfirmationDialog(owner,body,title,allow,decline).ShowDialog() == true;
}
