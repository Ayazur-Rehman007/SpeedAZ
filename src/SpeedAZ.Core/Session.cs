namespace SpeedAZ.Core;

// A single worker assigns strictly increasing sequence numbers to readings.
public sealed class Session
{
    private readonly Dictionary<DateOnly, Usage> days = [];
    private long lastSequence;
    public Usage? Total { get; private set; }
    public Usage? On(DateOnly day) => days.TryGetValue(day, out var usage) ? usage : null;

    public bool Record(long sequence, DateOnly day, Reading reading)
    {
        if (sequence <= lastSequence || reading is not { State: Quality.Live, Delta: Counters delta })
            return false;

        lastSequence = sequence;
        days[day] = days.GetValueOrDefault(day).Add(delta);
        Total = Total.GetValueOrDefault().Add(delta);
        return true;
    }
}
