namespace EDTIckMonitor;

public class TickConfirmation
{
    public long TickId { get; }
    public string SystemName { get; }
    public string FactionName { get; }
    public DateTimeOffset MinTime { get; }
    public DateTimeOffset MaxTime { get; }

    public TickConfirmation(
        long tickId,
        string systemName,
        string factionName,
        DateTimeOffset minTime,
        DateTimeOffset maxTime)
    {
        TickId = tickId;
        SystemName = systemName;
        FactionName = factionName;
        MinTime = minTime;
        MaxTime = maxTime;
    }
}
