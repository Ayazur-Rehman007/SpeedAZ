using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using SpeedAZ.Core;
using SpeedAZ.Data;
using SpeedAZ.Network;

namespace SpeedAZ.App;

internal sealed record Request(Preferences Options, bool Paused, int Generation);
internal sealed record Frame(Request Request, Adapter[] Choices, Adapter? Active, bool Multiple,
    Reading Reading, Usage? Today, Usage? Session, bool StorageError, Latency? Ping, TimeSpan At, DateTimeOffset Timestamp);

internal sealed class MonitorWorker(Func<Request> selection, Action<Frame> publish)
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly RateMeter meter = new();
    private Adapter[] choices = [];
    private Route[] routes = [];
    private TimeSpan nextRefresh, nextPing;
    private Request? previous;
    private long sequence;
    private (Guid? Id, string? Target) endpoint;
    private Task<Probe>? pending;
    private LatencyWindow window = new();
    private Latency? latency;

    public static int? RetentionOverride { get; } = int.TryParse(Environment.GetEnvironmentVariable("SPEEDAZ_RETENTION_DAYS"), out int n)
        && n is >= 1 and <= 3650 ? n : null;

    public async Task<bool> RunAsync(CancellationToken token)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpeedAZ");
        using var recorder = new UsageRecorder(directory, RetentionOverride ?? selection().Options.RetentionDays);
        try
        {
            while (!token.IsCancellationRequested)
            {
                var request = selection();
                var start = clock.Elapsed;
                await PollAsync(recorder, request, token);
                var delay = TimeSpan.FromMilliseconds(request.Options.RefreshMs) - (clock.Elapsed - start);
                await Task.Delay(delay.TotalMilliseconds < 10 ? TimeSpan.FromMilliseconds(10) : delay, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            recorder.Flush(DateOnly.FromDateTime(DateTime.Now));
            if (pending != null)
                try { await pending; } catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }
        return !recorder.StorageError;
    }

    private async Task PollAsync(UsageRecorder recorder, Request request, CancellationToken token)
    {
        var options = request.Options;
        Adapter? adapter = null;
        Route? route = null;
        Reading reading;
        try
        {
            if (clock.Elapsed >= nextRefresh || previous?.Options.Manual != options.Manual)
            {
                choices = Adapter.List();
                routes = WindowsRoutes.Resolve(choices);
                nextRefresh = clock.Elapsed + TimeSpan.FromSeconds(3);
            }
            route = Routing.Choose(routes, options.Manual);
            adapter = choices.FirstOrDefault(a => a.Id == (options.Manual ?? route?.Id));
            var counters = request.Paused ? null : adapter?.Read();
            if (previous?.Generation != request.Generation)
                meter.Measure(Guid.Empty, null, clock.Elapsed);
            reading = meter.Measure(adapter?.Id ?? Guid.Empty, counters, clock.Elapsed);
        }
        catch (Win32Exception)
        {
            meter.Measure(Guid.Empty, null, clock.Elapsed);
            reading = new(Quality.ReadError);
        }

        var timestamp = DateTimeOffset.Now;
        previous = request;
        if (request.Generation != selection().Generation) return;
        var at = clock.Elapsed;
        bool connected = reading.State is not (Quality.ReadError or Quality.Disconnected);
        string? target = connected && options.PingEnabled ?
            (options.Target.Length == 0 ? route?.Gateway : options.Target) : null;
        await UpdatePingAsync(adapter?.Id, target, options, token);
        recorder.Observe(++sequence, DateOnly.FromDateTime(timestamp.DateTime), reading);
        publish(new(request, choices, adapter, routes.Length > 1 && routes[0].Id != routes[1].Id,
            reading, recorder.Today, recorder.SessionTotal, recorder.StorageError, latency, at, timestamp));
    }

    private async Task UpdatePingAsync(Guid? id, string? target, Preferences options, CancellationToken token)
    {
        if (endpoint != (id, target))
        {
            endpoint = (id, target);
            window = new();
            latency = null;
            nextPing = TimeSpan.Zero;
            if (pending != null) discardPending = true;
        }
        if (pending is { IsCompleted: true })
        {
            var result = await pending;
            if (!discardPending) latency = window.Add(result);
            discardPending = false;
            pending = null;
        }
        if (target == null || pending != null || clock.Elapsed < nextPing) return;
        nextPing = clock.Elapsed + TimeSpan.FromSeconds(options.PingSeconds);
        pending = LatencyProbe.SendAsync(target, options.TimeoutMs, token);
    }

    private bool discardPending;
}
