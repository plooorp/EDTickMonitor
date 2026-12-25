namespace EDTIckMonitor;

public class TickConfirmationEvent : EventArgs
{
    public string SystemName { get; }
    public string FactionName { get; }
    public DateTimeOffset MinTime { get; }
    public DateTimeOffset MaxTime { get; }

    public TickConfirmationEvent(
        string systemName,
        string factionName,
        DateTimeOffset minTime,
        DateTimeOffset maxTime)
    {
        SystemName = systemName;
        FactionName = factionName;
        MinTime = minTime;
        MaxTime = maxTime;
    }
}
