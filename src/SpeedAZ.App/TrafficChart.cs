using System.Windows;
using System.Windows.Media;
using SpeedAZ.Core;

namespace SpeedAZ.App;

public sealed class TrafficChart : FrameworkElement
{
    private const double Gutter = 92;
    private readonly System.Windows.Controls.ToolTip tip = new();

    public TrafficChart()
    {
        System.Windows.Automation.AutomationProperties.SetName(this, "Download and upload over the last 60 seconds");
        MouseMove += (_, e) => Inspect(e.GetPosition(this).X);
        MouseLeave += (_, _) => tip.IsOpen = false;
        IsVisibleChanged += (_, _) => { if (!IsVisible) tip.IsOpen = false; };
    }

    private void Inspect(double x)
    {
        if (DataContext is not Dashboard model || x < Gutter || ActualWidth <= Gutter)
        {
            tip.IsOpen = false;
            return;
        }
        var samples = model.Points.ToArray();
        if (samples.Length == 0) return;
        var time = samples[^1].Time.TotalSeconds - 60 * (ActualWidth - x) / (ActualWidth - Gutter);
        var nearest = samples.MinBy(point => Math.Abs(point.Time.TotalSeconds - time));
        if (Math.Abs(nearest.Time.TotalSeconds - time) > model.Options.RefreshMs / 1800d)
        {
            tip.IsOpen = false;
            return;
        }
        tip.Content = $"{nearest.Timestamp:HH:mm:ss.fff}   ↓ {Display.Rate(nearest.Rates?.Download, model.Options.Bits)}   ↑ {Display.Rate(nearest.Rates?.Upload, model.Options.Bits)}";
        tip.PlacementTarget = this;
        tip.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
        tip.HorizontalOffset = Math.Clamp(x - 90, 0, Math.Max(0, ActualWidth - 260));
        tip.VerticalOffset = -32;
        tip.IsOpen = true;
    }

    protected override void OnRender(DrawingContext context)
    {
        if (DataContext is not Dashboard model || !IsVisible) return;
        var samples = model.Points.ToArray();
        if (samples.Length == 0 || ActualWidth <= Gutter) return;
        if (IsMouseOver) Inspect(System.Windows.Input.Mouse.GetPosition(this).X);
        context.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var peak = samples.Max(p => p.Rates is Rates r ? Math.Max(r.Download, r.Upload) : (double?)null);
        if (peak == null) return;
        double high = Math.Max(1, peak.Value);
        var grid = new Pen((Brush)FindResource("Line"), 1);
        for (int i = 0; i <= 4; i++)
        {
            double y = ActualHeight * i / 4;
            if (i % 2 == 0)
            {
                var label = new FormattedText(Display.Rate(high * (4 - i) / 4, model.Options.Bits),
                    System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 12, (Brush)FindResource("Muted"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                context.DrawText(label, new Point(0, y - label.Height / 2));
            }
            context.DrawLine(grid, new(Gutter, y), new(ActualWidth, y));
        }
        Draw("Down", r => r.Download);
        Draw("Up", r => r.Upload);

        void Draw(string color, Func<Rates, double> value)
        {
            var stroke = new Pen((Brush)FindResource(color), 2.3) { LineJoin = PenLineJoin.Round };
            Point? last = null;
            TimeSpan previous = default;
            foreach (var (time, rates, _) in samples)
            {
                if (rates == null) { last = null; continue; }
                var point = new Point(Gutter + (ActualWidth - Gutter) * (1 - (samples[^1].Time - time).TotalSeconds / 60),
                    ActualHeight * (1 -  value(rates.Value) / high));
                if (last is Point start && (time - previous).TotalSeconds <= 5)
                    context.DrawLine(stroke, start, point);
                previous = time;
                last = point;
            }
            if (last is Point end) context.DrawEllipse(stroke.Brush, null, end, 3, 3);
        }
    }
}
