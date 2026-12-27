using SpeedAZ.Core;

namespace SpeedAZ.UnitTests;

public class DesktopTests
{
    [Fact]
    public void PreviousPreferencesKeepCompactDefaultsAndBoundRetention()
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<Preferences>("{}")!;
        Assert.Equal(90, settings.RetentionDays);
        Assert.False(settings.ShowLatency);
        Assert.Equal(Layout.Compact, settings.Mode);
        Assert.True((settings with { RetentionDays = 1 }).Valid());
        Assert.True((settings with { RetentionDays = 3650 }).Valid());
        Assert.False((settings with { RetentionDays = 0 }).Valid());
        Assert.False((settings with { RetentionDays = 3651 }).Valid());
    }

    [Fact]
    public void UsesOnlyRoutedInterfacesAndHonorsManualChoice()
    {
        var wifi = new Route(Guid.NewGuid(), AdapterKind.WiFi, false, "192.168.1.1");
        var vpn = new Route(Guid.NewGuid(), AdapterKind.VpnOrTunnel, true, null);
        var other = new Route(Guid.NewGuid(), AdapterKind.Ethernet, true, null);
        Assert.Null(Routing.Choose([]));
        Assert.Null(Routing.Choose([wifi with { Kind = AdapterKind.Loopback }]));
        Assert.Equal(wifi, Routing.Choose([other, wifi]));
        Assert.Equal(vpn, Routing.Choose([wifi, vpn]));
        Assert.Equal(wifi, Routing.Choose([vpn, wifi], wifi.Id));
        Assert.Null(Routing.Choose([wifi], vpn.Id));
        Assert.Equal(other, Routing.Choose([other]));
    }

    [Fact]
    public void WindowSeparatesTimeoutFromUnavailableAndExpiresOldAttempts()
    {
        var window = new LatencyWindow();
        Assert.Null(window.Add(new(ProbeState.Unavailable)).Loss);
        Assert.Equal(100d, window.Add(new(ProbeState.Timeout)).Loss);
        window.Add(new(ProbeState.Reply, 10));
        window.Add(new(ProbeState.Reply, 30));
        var stats = window.Add(new(ProbeState.Reply, 20));
        Assert.Equal(20d, stats.Average);
        Assert.Equal(10, stats.Minimum);
        Assert.Equal(30, stats.Maximum);
        Assert.Equal(15d, stats.Jitter);
        Assert.Equal(25d, stats.Loss);
        for (int i = 0; i < 30; i++) stats = window.Add(new(ProbeState.Timeout));
        Assert.Null(stats.Average);
        Assert.Null(stats.Jitter);
        Assert.Equal(30, stats.Count);
    }

    [Fact]
    public void SettingsRoundTripAndRejectOutOfRangeValues()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var settings = Preferences.Load(path);
            Assert.True(settings.CloseToTray);
            Assert.False(settings.StartAtLogin);
            settings.Manual = Guid.NewGuid();
            settings.Target = "example.org";
            settings.Save(path);
            settings = settings with { X = -100, Bits = true };
            settings.Save(path);
            Assert.Equal(settings, Preferences.Load(path));
            Assert.Throws<InvalidDataException>(() => (settings with { PingSeconds = 0 }).Save(path));
            Assert.Equal(settings, Preferences.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(null, false, "—")]
    [InlineData(0d, false, "0 B/s")]
    [InlineData(1000d, false, "1 KB/s")]
    [InlineData(125000d, true, "1 Mb/s")]
    [InlineData(1000000000d, false, "1 GB/s")]
    public void ScalesRates(double? bytes, bool bits, string expected) =>
        Assert.Equal(expected, Display.Rate(bytes, bits));
}
