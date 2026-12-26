using System.Windows;
using System.Windows.Media;
using SpeedAZ.Core;

namespace SpeedAZ.App;

public sealed class TrafficChart : FrameworkElement
{
    protected override void OnRender(DrawingContext context)
    {
        if (DataContext is not Dashboard model || !IsVisible) return;
        var samples = model.Points.ToArray();
        if (samples.Length == 0) return;
        double high = Math.Max(1, samples.Max(p => Math.Max(p.Rates?.Download ?? 0, p.Rates?.Upload ?? 0)));
        var grid = new Pen((Brush)FindResource("Line"), 1);
        for (int i = 0; i <= 4; i++)
        {
            double y = ActualHeight * i / 4;
            context.DrawLine(grid, new(0, y), new(ActualWidth, y));
        }
        Draw("Down", r => r.Download);
        Draw("Up", r => r.Upload);

        void Draw(string color, Func<Rates, double> value)
        {
            var stroke = new Pen((Brush)FindResource(color), 2.3) { LineJoin = PenLineJoin.Round };
            Point? last = null;
            TimeSpan previous = default;
            foreach (var (time, rates) in samples)
            {
                if (rates == null) { last = null; continue; }
                var point = new Point(ActualWidth * (1 - (samples[^1].Time - time).TotalSeconds / 60),
                    ActualHeight * (1 - .94 * value(rates.Value) / high));
                if (last is Point start && (time - previous).TotalSeconds <= 5)
                    context.DrawLine(stroke, start, point);
                previous = time;
                last = point;
            }
            if (last is Point end) context.DrawEllipse(stroke.Brush, null, end, 3, 3);
        }
    }
}
