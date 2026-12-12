using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WinToolkit.Domain;

namespace WinToolkit.Desktop;

public sealed class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(nameof(Samples),typeof(MonitorPoint[]),typeof(TrendChart),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points),typeof(PerformancePoint[]),typeof(TrendChart),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind),typeof(string),typeof(TrendChart),new FrameworkPropertyMetadata("CPU",FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(nameof(LineBrush),typeof(Brush),typeof(TrendChart),new FrameworkPropertyMetadata(Brushes.DodgerBlue,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SecondBrushProperty = DependencyProperty.Register(nameof(SecondBrush),typeof(Brush),typeof(TrendChart),new FrameworkPropertyMetadata(Brushes.Goldenrod,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(nameof(GridBrush),typeof(Brush),typeof(TrendChart),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty LabelBrushProperty = DependencyProperty.Register(nameof(LabelBrush),typeof(Brush),typeof(TrendChart),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));
    public MonitorPoint[]? Samples { get => (MonitorPoint[]?)GetValue(SamplesProperty); set => SetValue(SamplesProperty,value); }
    public PerformancePoint[]? Points { get => (PerformancePoint[]?)GetValue(PointsProperty); set => SetValue(PointsProperty,value); }
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty,value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty,value); }
    public Brush SecondBrush { get => (Brush)GetValue(SecondBrushProperty); set => SetValue(SecondBrushProperty,value); }
    public Brush GridBrush { get => (Brush)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty,value); }
    public Brush LabelBrush { get => (Brush)GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty,value); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double width = Math.Max(0,ActualWidth-2), height = Math.Max(0,ActualHeight-22);
        if (width < 2 || height < 2) return;
        var series = new List<(double X,double? Y)[]>();
        if (Kind == "Test" && Points is { Length: >0 } points)
            series.AddRange(points.GroupBy(p => p.Series).Select(g => g.Select(p => (p.Seconds,(double?)p.Value)).ToArray()));
        else if (Samples is { Length: >0 } samples)
        {
            double X(MonitorPoint p) => (p.Captured-samples[0].Captured).TotalSeconds;
            Func<MonitorPoint,double?> one = Kind switch { "RAM" => p => p.Memory,"Disk" => p => p.DiskRead,"Network" => p => p.Receive,_ => p => p.Cpu };
            series.Add(samples.Select(p => (X(p),one(p))).ToArray());
            if (Kind is "Disk" or "Network") series.Add(samples.Select(p => (X(p),Kind == "Disk" ? p.DiskWrite : p.Send)).ToArray());
        }
        var finite = series.SelectMany(s => s).Where(p => p.Y is { } y && double.IsFinite(y) && y >= 0).ToArray();
        double maxY = Kind is "CPU" or "RAM" ? 100 : Math.Max(1,finite.Select(p => p.Y!.Value).DefaultIfEmpty(1).Max());
        double maxX = Math.Max(1,series.SelectMany(s => s).Select(p => p.X).DefaultIfEmpty(1).Max());
        var grid = new Pen(GridBrush,1);
        for (int i=0;i<3;i++) dc.DrawLine(grid,new(0,18+height*i/2),new(width,18+height*i/2));
        var label = new FormattedText($"0 – {maxY:N1}",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),11,LabelBrush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(label,new(0,0));
        for (int n=0;n<series.Count;n++)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                bool begun = false;
                foreach (var p in series[n])
                {
                    if (p.Y is not { } y || !double.IsFinite(y) || y < 0) { begun = false; continue; }
                    var location = new Point(Math.Clamp(p.X/maxX,0,1)*width,18+(1-Math.Clamp(y/maxY,0,1))*height);
                    if (!begun) { context.BeginFigure(location,false,false); begun = true; }
                    else context.LineTo(location,true,false);
                }
            }
            geometry.Freeze(); dc.DrawGeometry(null,new Pen(n%2 == 0 ? LineBrush : SecondBrush,2),geometry);
            var visible = series[n].Where(p => p.Y is { } value && double.IsFinite(value) && value >= 0).ToArray();
            if (visible.Length == 1 && visible[0].Y is { } single)
                dc.DrawEllipse(n%2 == 0 ? LineBrush : SecondBrush,null,new(visible[0].X/maxX*width,18+(1-Math.Clamp(single/maxY,0,1))*height),2,2);
        }
    }
}
