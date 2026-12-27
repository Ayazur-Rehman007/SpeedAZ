using System.Text.Json;

namespace SpeedAZ.Core;

public enum Appearance { System, Dark, Light }
public enum Layout { Compact, Detailed }
public enum Corner { BottomRight, BottomLeft, TopRight, TopLeft, BottomCenter, TopCenter }

public sealed record Preferences
{
    public bool AutomaticUpdates { get; set; }
    public bool IncludePreviews { get; set; }
    public bool StartAtLogin { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool MinimizeToTray { get; set; }
    public bool Meter { get; set; } = true;
    public bool Widget { get; set; }
    public bool Topmost { get; set; } = true;
    public bool Locked { get; set; }
    public bool HideFullscreen { get; set; } = true;
    public bool ShowLatency { get; set; }
    public bool ShowToday { get; set; } = true;
    public bool Bits { get; set; }
    public bool PingEnabled { get; set; } = true;
    public string Target { get; set; } = "";
    public int PingSeconds { get; set; } = 10;
    public int TimeoutMs { get; set; } = 1500;
    public int RetentionDays { get; set; } = 90;
    public int RefreshMs { get; set; } = 1000;
    public double Opacity { get; set; } = .94;
    public double FontSize { get; set; } = 14;
    public double? X { get; set; }
    public double? Y { get; set; }
    public string Monitor { get; set; } = "";
    public Corner Position { get; set; }
    public Appearance Theme { get; set; } = Appearance.Light;
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public WindowPlacement? Window { get; set; }
    public Layout Mode { get; set; }
    public Guid? Manual { get; set; }

    public bool Valid() => RetentionDays is >= 1 and <= 3650 && RefreshMs is >= 250 and <= 4000 && PingSeconds is >= 3 and <= 300 &&
        TimeoutMs is >= 250 and <= 5000 && Opacity is >= .35 and <= 1 && FontSize is >= 10 and <= 24 &&
        OffsetX is >= -8192 and <= 8192 && OffsetY is >= -8192 and <= 8192 &&
        Target != null && (Target.Length == 0 || Uri.CheckHostName(Target) != UriHostNameType.Unknown) &&
        Enum.IsDefined(Theme) && Enum.IsDefined(Position) && Enum.IsDefined(Mode);

    public static Preferences Load(string path)
    {
        if (!File.Exists(path))
            return new() { RefreshMs = int.TryParse(Environment.GetEnvironmentVariable("SPEEDAZ_INTERVAL_MS"),
                out int ms) && ms is >= 250 and <= 4000 ? ms : 1000 };
        var settings = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
        return settings?.Valid() == true ? settings : throw new InvalidDataException("Invalid preferences");
    }

    public void Save(string path)
    {
        if (!Valid()) throw new InvalidDataException("Invalid preferences");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this));
        File.Move(path + ".tmp", path, true);
    }
}
