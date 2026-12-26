namespace SpeedAZ.Core;

public readonly record struct Counters(ulong Received, ulong Sent);
public readonly record struct Rates(double Download, double Upload);
public enum Quality { Baseline, Live, Disconnected, Switched, Reset, InvalidTime, Gap, ReadError }

public readonly record struct Reading(Quality State, Counters? Delta = null, Rates? Speed = null);

public sealed class RateMeter
{
    private readonly Lock gate = new();
    private (Guid Adapter, Counters Bytes, TimeSpan Time)? previous;

    public Rates? Observe(Counters? sample, TimeSpan now) =>
        Measure(Guid.Empty, sample, now).Speed;

    public Reading Measure(Guid adapter, Counters? sample, TimeSpan now)
    {
        lock (gate)
        {
            var last = previous;
            if (sample is not Counters end)
            {
                previous = null;
                return new(Quality.Disconnected);
            }

            previous = (adapter, end, now);
            if (last is not { } start) return new(Quality.Baseline);
            if (start.Adapter != adapter) return new(Quality.Switched);
            if (end.Received < start.Bytes.Received || end.Sent < start.Bytes.Sent)
                return new(Quality.Reset);

            double seconds = (now - start.Time).TotalSeconds;
            if (seconds <= 0) return new(Quality.InvalidTime);
            if (seconds > 5) return new(Quality.Gap);

            var delta = new Counters(end.Received - start.Bytes.Received, end.Sent - start.Bytes.Sent);
            return new(Quality.Live, delta, new Rates(delta.Received / seconds, delta.Sent / seconds));
        }
    }
}
