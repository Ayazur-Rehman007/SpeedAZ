using System.Drawing;

namespace SpeedAZ.Core;

// Save size in logical units and position relative to the monitor's work area.
public sealed record WindowPlacement(string Display, double X, double Y, double Width, double Height, bool Maximized);

public static class DesktopBounds
{
    public static Rectangle Restore(Rectangle work, double scale, WindowPlacement? saved)
    {
        int width = (int)Math.Clamp((saved?.Width ?? 1000) * scale, Math.Min(640 * scale, work.Width), work.Width);
        int height = (int)Math.Clamp((saved?.Height ?? 700) * scale, Math.Min(480 * scale, work.Height), work.Height);
        double x = saved == null ? (work.Width - width) / 2d : saved.X * scale;
        double y = saved == null ? (work.Height - height) / 2d : saved.Y * scale;
        return new(work.Left + (int)Math.Clamp(x, 0, work.Width - width),
            work.Top + (int)Math.Clamp(y, 0, work.Height - height), width, height);
    }

    public static Rectangle Clamp(Rectangle work, Rectangle rect)
    {
        int w = Math.Min(work.Width, rect.Width), h = Math.Min(work.Height, rect.Height);
        return new(Math.Clamp(rect.Left, work.Left, work.Right - w),
            Math.Clamp(rect.Top, work.Top, work.Bottom - h), w, h);
    }

    public static Rectangle Meter(Rectangle work, Size size, Corner position, double scale,
        int offsetX, int offsetY, Rectangle dashboard)
    {
        int margin = (int)Math.Ceiling(8 * scale);
        if (work.Width > size.Width + 2 * margin && work.Height > size.Height + 2 * margin)
            work.Inflate(-margin, -margin);
        int x = position switch
        {
            Corner.BottomCenter or Corner.TopCenter => work.Left + (work.Width - size.Width) / 2,
            Corner.BottomLeft or Corner.TopLeft => work.Left,
            _ => work.Right - size.Width
        };
        int y = position is Corner.TopLeft or Corner.TopCenter or Corner.TopRight ?
            work.Top : work.Bottom - size.Height;
        var desired = Clamp(work, new Rectangle(x + (int)(offsetX * scale), y + (int)(offsetY * scale),
            size.Width, size.Height));
        if (dashboard.IsEmpty || !desired.IntersectsWith(dashboard)) return desired;
        // Prefer free space on the same edge. Hide if no space exists.
        foreach (var candidate in new[]
        {
            new Point(dashboard.Left - size.Width - margin, desired.Y),
            new Point(dashboard.Right + margin, desired.Y),
            new Point(desired.X, dashboard.Top - size.Height - margin),
            new Point(desired.X, dashboard.Bottom + margin)
        })
        {
            var rect = Clamp(work, new Rectangle(candidate, size));
            if (!rect.IntersectsWith(dashboard)) return rect;
        }
        return Rectangle.Empty;
    }
}
