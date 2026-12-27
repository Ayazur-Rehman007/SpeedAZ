using System.ComponentModel;
using System.Windows.Threading;
using SpeedAZ.Core;
using SpeedAZ.Network;

namespace SpeedAZ.App;

internal sealed class Dashboard(Preferences options) : INotifyPropertyChanged
{
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private volatile Request request = new(options, false, 0);
    private Frame? frame;
    private Frame? queued;
    private readonly Queue<(TimeSpan Time, Rates? Rates, DateTimeOffset Timestamp)> points = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Sampled;
    public Preferences Options => request.Options;
    public bool Paused => request.Paused;
    public Adapter[] Adapters => frame?.Choices ?? [];
    public IEnumerable<(TimeSpan Time, Rates? Rates, DateTimeOffset Timestamp)> Points => points;
    private Rates? Speed => Paused ? null : frame?.Reading.Speed;
    public string Peak => points.Count == 0 ? "" : "Peak  " + Display.Rate(
        points.Max(p => p.Rates is Rates r ? Math.Max(r.Download, r.Upload) : (double?)null), Options.Bits);
    public string Download => Display.Rate(Speed?.Download, Options.Bits);
    public string Upload => Display.Rate(Speed?.Upload, Options.Bits);
    public Usage? Today => frame?.Timestamp.Date == DateTime.Today ? frame.Today : null;
    public bool StorageFailed => frame?.StorageError == true;
    public System.Windows.GridLength DownWidth => new((double)(Today?.Download ?? 0), System.Windows.GridUnitType.Star);
    public System.Windows.GridLength UpWidth => new((double)(Today?.Upload ?? 0), System.Windows.GridUnitType.Star);
    public string Received => Display.Amount(frame?.Today?.Download);
    public string Sent => Display.Amount(frame?.Today?.Upload);
    public string Total => Display.Amount(frame?.Today?.Total);
    public string Session => Display.Amount(frame?.Session?.Total);
    public string SessionDetail => $"↓ {Display.Amount(frame?.Session?.Download)}    ↑ {Display.Amount(frame?.Session?.Upload)}";
    public string Storage => frame?.StorageError == true ? "History unavailable · check local storage" : "";
    public string Connection => frame == null ? "Detecting connection…" : frame.Active is { } adapter &&
        (Paused || frame.Reading.State is not (Quality.Disconnected or Quality.ReadError)) ?
        $"{Kind(adapter.Kind)} connected  ·  {adapter.Name}" : "No active connection";
    public string Policy => Options.Manual != null ? "Manual selection" :
        frame?.Multiple == true ? "Multiple routes · measuring one interface" : "Automatic selection";
    public string Status => Paused ? "Paused" : frame?.Reading.State switch
    {
        Quality.Live => "Monitoring",
        Quality.Disconnected => "Disconnected",
        Quality.ReadError => "Read error · retrying",
        Quality.Reset => "Counter reset",
        Quality.Gap or Quality.InvalidTime => "Sampling gap",
        Quality.Switched => "Interface changed",
        _ => "Sampling"
    };
    private static string Kind(AdapterKind kind) => kind switch
    {
        AdapterKind.WiFi => "Wi-Fi",
        AdapterKind.VpnOrTunnel => "VPN / tunnel",
        _ => kind.ToString()
    };

    public string Destination => !Options.PingEnabled ? "ICMP disabled" :
        Options.Target.Length == 0 ? "Local gateway" : $"Custom · {Options.Target}";
    public string Ping => !Options.PingEnabled ? "Off" : Paused ? "—" : frame?.Ping?.Last switch
    {
        { State: ProbeState.Timeout } => "Timeout",
        { Milliseconds: 0 } => "<1 ms",
        { Milliseconds: long ms } => $"{ms} ms",
        _ => "Unavailable"
    };

    public string Statistics => !Options.PingEnabled ? "Ping is off" : Paused ? "Monitoring paused" : frame?.Ping is { } p ?
        $"Avg {Ms(p.Average)}    Min {Ms(p.Minimum)}    Max {Ms(p.Maximum)}    Jitter {Ms(p.Jitter)}    Loss {(p.Loss is double loss ? $"{loss:0.#}%" : "—")}" :
        "Waiting for latency samples";
    private static string Ms(double? n) => n.HasValue ? $"{n:0.#} ms" : "—";

    public void Configure(Preferences value, bool paused)
    {
        bool reset = paused != Paused || value.Manual != Options.Manual;
        request = new(value, paused, request.Generation + (reset ? 1 : 0));
        if (frame != null && (value.Target != frame.Request.Options.Target || !value.PingEnabled))
            frame = frame with { Ping = null };
        if (reset && frame != null) frame = frame with { Reading = new(Quality.Baseline), Ping = null };
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void Publish(Frame latest)
    {
        // Keep sampling even if the dispatcher is busy. Only the newest frame needs painting.
        if (Interlocked.Exchange(ref queued, latest) != null) return;
        dispatcher.InvokeAsync(() =>
        {
            var next = Interlocked.Exchange(ref queued, null)!;
            if (next.Request.Generation != request.Generation) return;
            var prior = frame;
            frame = next;
            points.Enqueue((next.At, Speed, next.Timestamp));
            while (points.Count > 241 || (next.At - points.Peek().Time).TotalSeconds > 60)
                points.Dequeue();
            if (prior == null || prior.Reading != frame.Reading || prior.Active != frame.Active ||
                prior.Multiple != frame.Multiple || prior.Today != frame.Today ||
                prior.Session != frame.Session || prior.StorageError != frame.StorageError ||
                prior.Ping != frame.Ping)
                Notify();
            else
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Peak)));
            Sampled?.Invoke();
        });
    }

    public Task<bool> MonitorAsync(CancellationToken token) =>
        Task.Run(() => new MonitorWorker(() => request, Publish).RunAsync(token));
}
