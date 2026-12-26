namespace SpeedAZ.Core;

public sealed record Route(Guid Id, AdapterKind Kind, bool IPv6, string? Gateway);

public static class Routing
{
    public static Route? Choose(IEnumerable<Route> routes, Guid? manual = null) =>
        routes.Where(r => r.Kind != AdapterKind.Loopback && (manual == null || r.Id == manual))
            .OrderByDescending(r => r.Kind == AdapterKind.VpnOrTunnel)
            .ThenBy(r => r.IPv6)
            .FirstOrDefault();
}

public static class Display
{
    public static string Rate(double? bytes, bool bits)
    {
        if (bytes is not double n) return "—";
        if (bits) n *= 8;
        int scale = 0;
        while (n >= 1000 && scale < 3) { n /= 1000; scale++; }
        string prefix = scale == 0 ? "" : " KMG"[scale].ToString();
        return $"{n:0.##} {prefix}{(bits ? "b" : "B")}/s";
    }

    public static string Amount(decimal? bytes) => bytes switch
    {
        null => "—",
        >= 1_000_000_000 => $"{Units.GB(bytes.Value):N2} GB",
        >= 10_000 => $"{Units.MB(bytes.Value):N2} MB",
        _ => $"{bytes:N0} B"
    };
}

public enum ProbeState { Unavailable, Timeout, Reply, Disabled, Waiting }
public readonly record struct Probe(ProbeState State, long? Milliseconds = null);
public sealed record Latency(Probe Last, double? Average, long? Minimum, long? Maximum,
    double? Jitter, double? Loss, int Count);

public sealed class LatencyWindow
{
    private readonly Queue<Probe> attempts = new();

    public Latency Add(Probe probe)
    {
        if (attempts.Count == 30) attempts.Dequeue();
        attempts.Enqueue(probe);
        var times = attempts.Where(p => p.State == ProbeState.Reply && p.Milliseconds.HasValue)
            .Select(p => p.Milliseconds!.Value).ToArray();
        double? jitter = times.Length < 2 ? null :
            times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).Average();
        int sent = attempts.Count(p => p.State is ProbeState.Timeout or ProbeState.Reply);
        return new(probe, times.Length == 0 ? null : times.Average(),
            times.Length == 0 ? null : times.Min(), times.Length == 0 ? null : times.Max(),
            jitter, sent == 0 ? null : 100d * (sent - times.Length) / sent, attempts.Count);
    }
}
