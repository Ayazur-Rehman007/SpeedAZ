namespace SpeedAZ.Core;

public readonly record struct Counters(ulong Received, ulong Sent);
public readonly record struct Rates(double Download, double Upload);

public sealed class RateMeter
{
    private (Counters Bytes, TimeSpan Time)? previous;

    public Rates? Observe(Counters? sample, TimeSpan now)
    {
        var last = previous;
        previous = sample is Counters bytes ? (bytes, now) : null;
        if (last is not { } start || sample is not Counters end ||
            end.Received < start.Bytes.Received || end.Sent < start.Bytes.Sent)
            return null;

        double seconds = (now - start.Time).TotalSeconds;
        if (seconds <= 0 || seconds > 5)
            return null;

        return new Rates((end.Received - start.Bytes.Received) / seconds,
                         (end.Sent - start.Bytes.Sent) / seconds);
    }
}
