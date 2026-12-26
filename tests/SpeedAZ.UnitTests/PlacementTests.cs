using System.Drawing;
using SpeedAZ.Core;

namespace SpeedAZ.UnitTests;

public class PlacementTests
{
    [Theory]
    [InlineData(1280, 680, 1)]
    [InlineData(1280, 680, 2)]
    [InlineData(1920, 1040, 1.25)]
    [InlineData(2560, 1392, 1.5)]
    [InlineData(3840, 2100, 1.75)]
    [InlineData(3840, 2100, 2)]
    public void FitsWorkAreaAndClampsRemovedDisplay(int width, int height, double scale)
    {
        var area = new Rectangle(-width, 40, width, height);
        var normal = DesktopBounds.Restore(area, scale, null);
        Assert.True(area.Contains(normal));
        Assert.Equal(Math.Min(width, 1000 * scale), normal.Width);
        Assert.Equal(Math.Min(height, 700 * scale), normal.Height);
        var restored = DesktopBounds.Restore(area, scale, new("gone", 10000, -700, 900, 600, false));
        Assert.True(area.Contains(restored));
        Assert.Equal(area.Top, restored.Top);
        Assert.Equal(area.Right, restored.Right);
    }

    [Fact]
    public void WidgetAndMeterStayOnNegativeCoordinateMonitor()
    {
        var work = new Rectangle(-1600, -100, 1600, 880);
        var widget = DesktopBounds.Clamp(work, new(-1900, 900, 200, 80));
        Assert.Equal(new Rectangle(-1600, 700, 200, 80), widget);
        var meter = DesktopBounds.Meter(work, new(200, 32), Corner.BottomCenter, 1.5, 10, -20, default);
        Assert.Equal(-885, meter.X);
        Assert.Equal(738, meter.Bottom);
        var window = new Rectangle(-1050, 200, 700, 580);
        Assert.False(DesktopBounds.Meter(work, meter.Size, Corner.BottomCenter, 1, 0, 0, window)
            .IntersectsWith(window));
        Assert.True(DesktopBounds.Meter(work, meter.Size, Corner.BottomRight, 1, 0, 0, work).IsEmpty);
    }

    [Fact]
    public void RestoresThemeAndGeometryWithoutChangingLegacyEnumValues()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Assert.Equal(Appearance.Light, Preferences.Load(path).Theme);
            File.WriteAllText(path, """{"Theme":0,"Position":3,"X":-750,"Y":17,"Widget":true}""");
            var old = Preferences.Load(path);
            Assert.Equal(Appearance.System, old.Theme);
            Assert.Equal(Corner.TopLeft, old.Position);
            Assert.Equal(-750, old.X);
            var next = old with { Theme = Appearance.Dark, OffsetX = 8, OffsetY = -3,
                Window = new("screen", 90, 50, 820, 510, true), Locked = true };
            next.Save(path);
            Assert.Equal(next, Preferences.Load(path));
        }
        finally { File.Delete(path); }
    }
}
