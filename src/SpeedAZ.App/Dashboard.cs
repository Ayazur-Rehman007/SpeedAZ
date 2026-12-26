using System.ComponentModel;
using System.Windows.Threading;
using SpeedAZ.Core;
using SpeedAZ.Network;

namespace SpeedAZ.App;

public sealed class Dashboard : INotifyPropertyChanged
{
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private volatile Selection selection = new(null);
    private Rates? rates;
    public event PropertyChangedEventHandler? PropertyChanged;
    public Adapter[] Adapters { get; private set; } = [];
    public Adapter? Selected
    {
        get => selection.Adapter;
        set
        {
            if (value == null || value == Selected) return;
            selection = new(value);
            rates = null;
            Status = "Waiting for samples";
            Notify();
        }
    }

    public string Status { get; private set; } = "Finding adapters";
    public string Storage { get; private set; } = "";
    public string Download => Speed(rates?.Download);
    public string Upload => Speed(rates?.Upload);
    public string Today { get; private set; } = "—";
    public string Session { get; private set; } = "—";

    private static string Speed(double? bytes) => bytes is double value
        ? value < 1250 ? $"{value:N0} B/s" : $"{Units.Mbps(value):N2} Mbps"
        : "—";

    private static string Amount(decimal bytes) => bytes switch
    {
        >= 1_000_000_000 => $"{Units.GB(bytes):N2} GB",
        >= 10_000 => $"{Units.MB(bytes):N2} MB",
        _ => $"{bytes:N0} B"
    };

    private static string Summary(Usage? usage) => usage is Usage u
        ? $"↓ {Amount(u.Download)}    ↑ {Amount(u.Upload)}    Total {Amount(u.Total)}" : "—";

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void Apply(Frame frame)
    {
        if (!ReferenceEquals(selection, frame.Selection)) return;
        var list = frame.Choices;
        if (Selected is { } current && !list.Contains(current))
            list = [current, .. list.Where(a => a.Id != current.Id)];
        if (!Adapters.SequenceEqual(list)) Adapters = list;
        Today = Summary(frame.Today);
        Session = Summary(frame.Session);
        Storage = frame.StorageError ? "History unavailable · check local storage or other instances" : "";
        if (Selected == null && list.Length > 0)
        {
            Selected = list[0];
            return;
        }

        rates = frame.Reading.Speed;
        Status = frame.Reading.State switch
        {
            Quality.Live => "Connected · live",
            Quality.Disconnected => Selected == null ? "No active adapter" : "Disconnected · waiting for reconnect",
            Quality.ReadError => "Adapter unavailable · retrying",
            Quality.Reset => "Counter reset · resampling",
            Quality.Gap or Quality.InvalidTime => "Sampling interrupted · resuming",
            Quality.Switched => "Adapter changed · sampling",
            _ => "Connected · sampling"
        };
        Notify();
    }

    public Task<bool> MonitorAsync(CancellationToken token)
    {
        var worker = new MonitorWorker(() => selection, frame => dispatcher.InvokeAsync(() => Apply(frame)).Task);
        return Task.Run(() => worker.RunAsync(token));
    }
}
