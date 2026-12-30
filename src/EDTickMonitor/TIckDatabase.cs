using EDTIckMonitor;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EDTickMonitor;

public class TickDatabaseOptions
{
    public string Path { get; set; } = ":memory:";
}

public class TickDatabase : IDisposable
{
    public const long SUPPORTED_USER_VERSION = 1;
    private readonly ILogger<TickDatabase> m_logger;
    private readonly TickDatabaseOptions m_options;
    private readonly SqliteConnection m_connection;

    public TickDatabase(ILogger<TickDatabase> logger, IOptions<TickDatabaseOptions> options)
    {
        m_logger = logger;
        m_options = options.Value;
        if (!File.Exists(m_options.Path))
            m_logger.LogInformation($"No existing database found, creating new one at {m_options.Path}");
        m_connection = new SqliteConnection($"Data Source={m_options.Path}");
        m_connection.Open();
        using (SqliteCommand command = m_connection.CreateCommand())
        {
            command.CommandText = @"
                PRAGMA encoding = 'UTF-8';
                PRAGMA foreign_keys = ON;
                PRAGMA journal_mode = WAL;";
            command.ExecuteNonQuery();
        }
        EnsureSchema();
    }

    public SqliteTransaction BeginTransaction()
    {
        return m_connection.BeginTransaction();
    }

    public long InsertTick()
    {
        using (SqliteCommand command = m_connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO tick DEFAULT VALUES;";
            command.ExecuteNonQuery();
        }
        return LastInsertId(table: "tick");
    }

    public long InsertConfirmation(long tickId, TickConfirmationEvent confirmation)
    {
        using (SqliteCommand command = m_connection.CreateCommand())
        {
            command.CommandText = @"
                INSERT INTO confirmation(tick_id, system_name, faction_name, min_time, max_time)
                VALUES($tick_id, $system_name, $faction_name, $min_time, $max_time)";
            command.Parameters.AddWithValue("$tick_id", tickId);
            command.Parameters.AddWithValue("$system_name", confirmation.SystemName);
            command.Parameters.AddWithValue("$faction_name", confirmation.FactionName);
            command.Parameters.AddWithValue("$min_time", confirmation.MinTime.ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$max_time", confirmation.MaxTime.ToUnixTimeSeconds());
            command.ExecuteNonQuery();
        }
        return LastInsertId(table: "confirmation");
    }

    private long LastInsertId(string table, string idColumn = "id")
    {
        using SqliteCommand command = m_connection.CreateCommand();
        command.CommandText = $"SELECT {idColumn} FROM {table} WHERE ROWID = last_insert_rowid();";
        return (long)command.ExecuteScalar()!;
    }

    private void EnsureSchema()
    {
        long userVersion = UserVersion;
        if (userVersion == SUPPORTED_USER_VERSION)
            return;
        if (userVersion > SUPPORTED_USER_VERSION)
            throw new TickDatabaseException(
                $"The current database version is {userVersion} which exceeds " +
                $"this application's supported version of {SUPPORTED_USER_VERSION}. " +
                $"Did you downgrade the application?");
        SqliteTransaction transaction = m_connection.BeginTransaction();
        try
        {
            switch (userVersion)
            {
            case 0L:
                ApplySchema();
                break;
            // case 1L:
            //     UpgradeFrom1To2();
            //     goto case 2L;
            // case 2L:
            //     UpgradeFrom2To3();
            //     break;
            }
            transaction.Commit();
            UserVersion = SUPPORTED_USER_VERSION;
        }
        catch (SqliteException e)
        {
            transaction.Rollback();
            throw new TickDatabaseException(
                $"Failed to upgrade database from version {userVersion} " +
                $"to {SUPPORTED_USER_VERSION}", innerException: e);
        }
        finally
        {
            transaction.Dispose();
        }
    }

    private void ApplySchema()
    {
        using SqliteCommand command = m_connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE tick(
                id INTEGER PRIMARY KEY AUTOINCREMENT
            ) STRICT;

            CREATE TABLE confirmation(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                tick_id INTEGER NOT NULL,
                system_name TEXT NOT NULL,
                faction_name TEXT NOT NULL,
                min_time INTEGER NOT NULL,
                max_time INTEGER NOT NULL,

                FOREIGN KEY (tick_id) REFERENCES tick(id) ON DELETE CASCADE
            ) STRICT;

            CREATE INDEX idx_confirmation_time ON confirmation(min_time, max_time);";
        command.ExecuteNonQuery();
    }

    public SqliteConnection Connection => m_connection;

    public long UserVersion
    {
        get
        {
            using SqliteCommand command = m_connection.CreateCommand();
            command.CommandText = "PRAGMA user_version;";
            return (long)command.ExecuteScalar()!;
        }
        private set
        {
            using SqliteCommand command = m_connection.CreateCommand();
            command.CommandText = $"PRAGMA user_version = {value};";
            command.ExecuteNonQuery();
        }
    }

    public void Dispose()
    {
        m_connection.Close();
        m_connection.Dispose();
    }
}

public static class TickDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddTickDatabase(
        this IServiceCollection services,
        Action<TickDatabaseOptions>? options = null)
    {
        OptionsBuilder<TickDatabaseOptions> builder = services.AddOptions<TickDatabaseOptions>();
        builder.Configure(o => o.Path = "TickMonitor.sqlite");
        if (options is not null)
            builder.Configure(options);
        services.AddSingleton<TickDatabase>();
        return services;
    }
}

public class TickDatabaseException : Exception
{
    public TickDatabaseException() {}
    public TickDatabaseException(string message) : base(message) {}
    public TickDatabaseException(string message, Exception innerException) : base(message, innerException) {}
}
