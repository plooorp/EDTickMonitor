using EDTickMonitor.EDSM;
using EDTIckMonitor;
using Microsoft.Data.Sqlite;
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
    public const double INFLUENCE_DIFFERENCE_THRESHOLD = 0.01;
    private readonly ILogger<TickMonitor> m_logger;
    private readonly TickMonitorOptions m_options;
    private readonly EDSMApi m_edsm;
    private readonly TickDatabase m_db;
    private DateTimeOffset m_lastTick;
    private readonly Dictionary<string, Faction>[] m_influenceHistory;
    private int m_nextSystem = 0;

    public TickMonitor(ILogger<TickMonitor> logger, IOptions<TickMonitorOptions> options, EDSMApi edsm, TickDatabase db)
    {
        m_logger = logger;
        m_options = options.Value;
        m_edsm = edsm;
        m_db = db;

        m_influenceHistory = new Dictionary<string, Faction>[m_options.ReferenceSystems.Count];
        for (int i = 0; i < m_influenceHistory.Length; ++i)
            m_influenceHistory[i] = new Dictionary<string, Faction>();

        using SqliteCommand command = m_db.Connection.CreateCommand();
        command.CommandText = "SELECT max(max_time) FROM confirmation;";
        using SqliteDataReader reader = command.ExecuteReader();
        if (reader.Read())
        {
            if (reader.IsDBNull(0))
                m_lastTick = DateTimeOffset.MinValue;
            else
                m_lastTick = DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(0));
        }
    }

    public async Task<TickConfirmationEvent?> Step()
    {
        return await CheckNextSystem();
    }

    private async Task<TickConfirmationEvent?> CheckNextSystem()
    {
        SystemFactions? system = await m_edsm.SystemV1Factions(m_options.ReferenceSystems[m_nextSystem]);
        if (system is null)
            return null;
        TickConfirmationEvent? confirmationEvent = null;
        foreach (Faction faction in system.Factions)
        {
            m_logger.LogDebug("Sys: {System} Fac: {Faction} Inf: {Influence:P4}", system.Name, faction.Name, faction.Influence);
            if (!m_influenceHistory[m_nextSystem].ContainsKey(faction.Name))
            {
                m_influenceHistory[m_nextSystem].Add(faction.Name, faction);
                continue;
            }
            Faction prevFaction = m_influenceHistory[m_nextSystem][faction.Name];
            if (faction.LastUpdate > prevFaction.LastUpdate)
            {
                if (Math.Abs(faction.Influence - prevFaction.Influence) > INFLUENCE_DIFFERENCE_THRESHOLD
                    && (faction.LastUpdate - prevFaction.LastUpdate) < TimeSpan.FromDays(1))
                {
                    confirmationEvent = new TickConfirmationEvent(
                        systemName: system.Name,
                        factionName: faction.Name,
                        minTime: prevFaction.LastUpdate,
                        maxTime: faction.LastUpdate);

                    if (prevFaction.LastUpdate > m_lastTick
                        && faction.LastUpdate > m_lastTick)
                    {
                        m_logger.LogInformation(
                            "New tick detected in {system}:{faction}, inf " +
                            "changed from {previousInf:P} to {currentInf:P}",
                            system.Name, faction.Name, prevFaction.Influence, faction.Influence);

                        m_lastTick = faction.LastUpdate;
                        long tickId = m_db.InsertTick();
                        m_db.InsertConfirmation(new TickConfirmation(
                            tickId: tickId,
                            systemName: system.Name,
                            factionName: faction.Name,
                            minTime: prevFaction.LastUpdate,
                            maxTime: faction.LastUpdate
                        ));
                        TickDetected?.Invoke(this, confirmationEvent);
                        TickConfirmationDetected?.Invoke(this, confirmationEvent);
                    }
                    else
                    {
                        m_logger.LogInformation(
                            "New tick confirmation detected in {system}:{faction}, inf " +
                            "changed from {previousInf:P} to {currentInf:P}",
                            system.Name, faction.Name, prevFaction.Influence, faction.Influence);

                        using SqliteCommand command = m_db.Connection.CreateCommand();
                        command.CommandText = @"
                            SELECT tick_id
                            FROM confirmation
                            GROUP BY tick_id
                            HAVING
                                    ($min_time >= max(min_time) AND $min_time < min(max_time))
                                OR  ($max_time <= min(max_time) AND $max_time > max(min_time));";
                        command.Parameters.AddWithValue("$min_time", confirmationEvent.MinTime.ToUnixTimeSeconds());
                        command.Parameters.AddWithValue("$max_time", confirmationEvent.MaxTime.ToUnixTimeSeconds());
                        using SqliteDataReader reader = command.ExecuteReader();
                        while (reader.Read())
                        {
                            long tickId = reader.GetInt64(0);
                            m_db.InsertConfirmation(new TickConfirmation(
                                tickId: tickId,
                                systemName: system.Name,
                                factionName: faction.Name,
                                minTime: prevFaction.LastUpdate,
                                maxTime: faction.LastUpdate
                            ));
                        }
                        TickConfirmationDetected?.Invoke(this, confirmationEvent);
                    }
                }
                m_influenceHistory[m_nextSystem][faction.Name] = faction;
            }
        }
        m_nextSystem = (m_nextSystem + 1) % m_options.ReferenceSystems.Count;
        return confirmationEvent;
    }

    public EventHandler<TickConfirmationEvent>? TickDetected;
    public EventHandler<TickConfirmationEvent>? TickConfirmationDetected;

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
        services.AddTickDatabase();
        services.AddHostedService<TickMonitor>();
        return services;
    }
}
