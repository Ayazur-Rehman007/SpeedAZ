using System.ComponentModel;
using System.Diagnostics;
using SpeedAZ.Core;
using SpeedAZ.Network;

namespace SpeedAZ.App;

public sealed class Dashboard : INotifyPropertyChanged
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private RateMeter meter = new();
    private Adapter? selected;
    private Rates? rates;

    public event PropertyChangedEventHandler? PropertyChanged;
    public Adapter[] Adapters { get; private set; } = [];
    public Adapter? Selected
    {
        get => selected;
        set
        {
            if (selected == value) return;
            selected = value;
            meter = new();
            Show(null, value == null ? "No adapter selected" : "Waiting for samples");
        }
    }

    public string Status { get; private set; } = "Finding adapters";
    public string Download => Format(rates?.Download);
    public string Upload => Format(rates?.Upload);

    private static string Format(double? speed) => speed switch
    {
        null => "—",
        >= 1048576 => $"{speed / 1048576:N2} MiB/s",
        >= 1024 => $"{speed / 1024:N1} KiB/s",
        _ => $"{speed:N0} B/s"
    };

    private void Show(Rates? result, string status)
    {
        rates = result;
        Status = status;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    public async Task MonitorAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        int tick = 0;
        do
        {
            try
            {
                if (tick++ % 5 == 0)
                {
                    var list = await Task.Run(Adapter.List, token);
                    if (!list.SequenceEqual(Adapters))
                    {
                        var choice = list.FirstOrDefault(a => a.Id == Selected?.Id);
                        Adapters = list;
                        Selected = choice ?? list.FirstOrDefault();
                        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Adapters)));
                    }
                }

                if (Selected is not { } adapter)
                {
                    Show(null, "No active adapter");
                    continue;
                }

                var current = meter;
                var sample = await Task.Run(adapter.Read, token);
                if (current != meter) continue;
                var result = meter.Observe(sample, clock.Elapsed);
                Show(result, sample == null ? "Disconnected" :
                    result == null ? "Waiting for samples" : "Live · interface traffic");
            }
            catch (Win32Exception)
            {
                meter = new();
                Show(null, "Adapter unavailable · retrying");
            }
        } while (await timer.WaitForNextTickAsync(token));
    }
}
