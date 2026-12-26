using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using SpeedAZ.Core;
using SpeedAZ.Data;
using SpeedAZ.Network;

namespace SpeedAZ.App;

internal sealed record Selection(Adapter? Adapter);
internal sealed record Frame(Selection Selection, Adapter[] Choices, Reading Reading,
    Usage? Today, Usage? Session, bool StorageError);

internal sealed class MonitorWorker(Func<Selection> selection, Func<Frame, Task> publish)
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly RateMeter meter = new();
    private Adapter[] choices = [];
    private TimeSpan nextRefresh;
    private Selection? previous;
    private long sequence;

    private static int Setting(string key, int minimum, int maximum, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(key), out int value) &&
        value >= minimum && value <= maximum ? value : fallback;

    public async Task<bool> RunAsync(CancellationToken token)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpeedAZ");
        using var recorder = new UsageRecorder(directory, Setting("SPEEDAZ_RETENTION_DAYS", 1, 3650, 90));
        var interval = TimeSpan.FromMilliseconds(Setting("SPEEDAZ_INTERVAL_MS", 250, 4000, 1000));
        try
        {
            await Monitoring.RunAsync(interval, _ => PollAsync(recorder), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally { recorder.Flush(DateOnly.FromDateTime(DateTime.Now)); }
        return !recorder.StorageError;
    }

    private async Task PollAsync(UsageRecorder recorder)
    {
        var request = selection();
        var adapter = request.Adapter;
        Reading reading;
        try
        {
            if (clock.Elapsed >= nextRefresh)
            {
                nextRefresh = clock.Elapsed + TimeSpan.FromSeconds(5);
                choices = Adapter.List();
            }

            var counters = adapter?.Read();
            var now = clock.Elapsed;
            bool changed = previous != null && !ReferenceEquals(previous, request);
            if (changed) meter.Measure(Guid.Empty, null, now);
            reading = meter.Measure(adapter?.Id ?? Guid.Empty, counters, now);
            if (changed && reading.State == Quality.Baseline) reading = new(Quality.Switched);
        }
        catch (Win32Exception)
        {
            meter.Measure(Guid.Empty, null, clock.Elapsed);
            reading = new(Quality.ReadError);
        }

        previous = request;
        // A selection change during the native read invalidates the entire interval.
        if (!ReferenceEquals(request, selection())) return;
        recorder.Observe(++sequence, DateOnly.FromDateTime(DateTime.Now), reading);
        await publish(new(request, choices, reading, recorder.Today, recorder.SessionTotal, recorder.StorageError));
    }
}
