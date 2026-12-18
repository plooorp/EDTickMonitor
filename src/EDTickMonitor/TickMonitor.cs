using EDTickMonitor.EDSM;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace EDTickMonitor;

public class TickMonitorConfig
{
    /// <summary>
    /// Logger to be used by <see cref="TickMonitor"/>. Defaults to
    /// <see cref="NullLogger"/> if never set explicitly.
    /// </summary>
    public ILogger<TickMonitor> Logger { get; set; } = NullLogger<TickMonitor>.Instance;
    /// <summary>
    /// List of systems <see cref="TickMonitor"/> will use to fetch information
    /// from. These systems should preferably be systems with high player
    /// traffic volumes as these are more likely to be frequently updated by
    /// players passing through.
    /// </summary>
    public IList<string> ReferenceSystems { get; set; } =
    [
        // population hubs
        "Diaguandri",
        "Shinrarta Dezhra",
        "Sol",
        // engineer
        "Alioth",
        "Arque",
        "Deciat",
        "Kuk",
        "Kuwemaki",
        "Laksak",
        "Leesti",
        "Wolf 397",
        "Wyrd",
        // powerplay
        "Cubeo",
        "Gateway",
        "Kamadhenu",
        "Lembava"
    ];
    /// <summary>
    /// Interval (in seconds) at which a new system system from
    /// <see cref="ReferenceSystems"/> is queried.
    /// </summary>
    public int CheckInterval { get; set; } = 60;
}

public class TickMonitor : IDisposable
{
    private readonly TickMonitorConfig m_config;
    private readonly EDSMApi m_edsm;
    private readonly bool m_edsmInjected;
    private DateTimeOffset m_lastTick = DateTimeOffset.MinValue;
    private readonly Dictionary<string, Faction>[] m_influenceHistory;
    private int m_nextSystem = 0;

    public TickMonitor()
        : this(new TickMonitorConfig(), new EDSMApi(), edsmInjected: false)
    {}

    public TickMonitor(TickMonitorConfig config)
        : this(config, new EDSMApi(), edsmInjected: false)
    {}

    public TickMonitor(TickMonitorConfig config, EDSMApi edsm)
        : this(config, edsm, edsmInjected: true)
    {}

    private TickMonitor(TickMonitorConfig config, EDSMApi edsm, bool edsmInjected)
    {
        m_config = config;
        m_edsm = edsm;
        m_edsmInjected = edsmInjected;
        m_influenceHistory = new Dictionary<string, Faction>[m_config.ReferenceSystems.Count];
        for (int i = 0; i < m_influenceHistory.Length; ++i)
            m_influenceHistory[i] = new Dictionary<string, Faction>();
    }

    private async Task CheckNextSystem()
    {
        SystemFactions? system = await m_edsm.SystemV1Factions(m_config.ReferenceSystems[m_nextSystem]);
        if (system is null)
            return;
        foreach (Faction faction in system.Factions)
        {
            m_config.Logger.LogDebug("Sys: {System} Fac: {Faction} Inf: {Influence:P}", system.Name, faction.Name, faction.Influence);
            if (!m_influenceHistory[m_nextSystem].ContainsKey(faction.Name))
            {
                m_influenceHistory[m_nextSystem].Add(faction.Name, faction);
                continue;
            }
            Faction prevFaction = m_influenceHistory[m_nextSystem][faction.Name];
            if (prevFaction.LastUpdate > m_lastTick
                && faction.LastUpdate > m_lastTick
                && Math.Abs(faction.Influence - prevFaction.Influence) >= 0.001)
            {
                m_config.Logger.LogInformation("Tick detected in {system}:{faction}, inf changed from {previousInf:P} to {currentInf:P}"
                    , system.Name, faction.Name, prevFaction.Influence, faction.Influence);
                m_influenceHistory[m_nextSystem][faction.Name] = faction;
                m_lastTick = DateTimeOffset.Now;
                TickDetected?.Invoke(this, EventArgs.Empty);
            }
        }
        m_nextSystem = (m_nextSystem + 1) % m_config.ReferenceSystems.Count;
    }

    public EventHandler<EventArgs>? TickDetected;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(m_config.CheckInterval));
        try
        {
            do
            {
                await CheckNextSystem();
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {}
    }

    public void Dispose()
    {
        if (!m_edsmInjected)
            m_edsm.Dispose();
    }
}
