using EDTickMonitor.EDSM;
using EDTIckMonitor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EDTickMonitor;

public class TickMonitorOptions
{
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

public class TickMonitor : BackgroundService
{
    private readonly ILogger<TickMonitor> m_logger;
    private readonly TickMonitorOptions m_options;
    private readonly EDSMApi m_edsm;
    private DateTimeOffset m_lastTick = DateTimeOffset.MinValue;
    private readonly Dictionary<string, Faction>[] m_influenceHistory;
    private int m_nextSystem = 0;

    public TickMonitor(ILogger<TickMonitor> logger, IOptions<TickMonitorOptions> options, EDSMApi edsm)
    {
        m_logger = logger;
        m_options = options.Value;
        m_edsm = edsm;
        m_influenceHistory = new Dictionary<string, Faction>[m_options.ReferenceSystems.Count];
        for (int i = 0; i < m_influenceHistory.Length; ++i)
            m_influenceHistory[i] = new Dictionary<string, Faction>();
    }

    public async Task<TickConfirmationEvent?> Step()
        => await CheckNextSystem();

    private async Task<TickConfirmationEvent?> CheckNextSystem()
    {
        SystemFactions? system = await m_edsm.SystemV1Factions(m_options.ReferenceSystems[m_nextSystem]);
        if (system is null)
            return null;
        TickConfirmationEvent? confirmation = null;
        foreach (Faction faction in system.Factions)
        {
            m_logger.LogDebug("Sys: {System} Fac: {Faction} Inf: {Influence:P}", system.Name, faction.Name, faction.Influence);
            if (!m_influenceHistory[m_nextSystem].ContainsKey(faction.Name))
            {
                m_influenceHistory[m_nextSystem].Add(faction.Name, faction);
                continue;
            }
            Faction prevFaction = m_influenceHistory[m_nextSystem][faction.Name];
            if (prevFaction.LastUpdate > m_lastTick
                && faction.LastUpdate > m_lastTick
                && Math.Abs(faction.Influence - prevFaction.Influence) >= 0.01)
            {
                m_logger.LogInformation("Tick detected in {system}:{faction}, inf changed from {previousInf:P} to {currentInf:P}"
                    , system.Name, faction.Name, prevFaction.Influence, faction.Influence);
                m_influenceHistory[m_nextSystem][faction.Name] = faction;
                m_lastTick = DateTimeOffset.Now;
                confirmation = new TickConfirmationEvent(
                    systemName: system.Name,
                    factionName: faction.Name,
                    minTime: prevFaction.LastUpdate,
                    maxTime: faction.LastUpdate);
                TickDetected?.Invoke(this, confirmation);
            }
        }
        m_nextSystem = (m_nextSystem + 1) % m_options.ReferenceSystems.Count;
        return confirmation;
    }

    public EventHandler<TickConfirmationEvent>? TickDetected;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(m_options.CheckInterval));
        try
        {
            do
            {
                await Step();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {}
    }
}

public static class TickMonitorServiceCollectionExtensions
{
    public static IServiceCollection AddTickMonitor(
        this IServiceCollection services,
        Action<TickMonitorOptions>? options = null)
    {
        OptionsBuilder<TickMonitorOptions> optionsBuilder = services.AddOptions<TickMonitorOptions>();
        if (options is not null)
            optionsBuilder.Configure(options);
        services.AddEDSMApi();
        services.AddHostedService<TickMonitor>();
        return services;
    }
}
