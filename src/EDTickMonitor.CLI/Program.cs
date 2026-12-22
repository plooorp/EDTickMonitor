using Microsoft.Extensions.Logging;
using Serilog;

namespace EDTickMonitor.CLI;

internal class Program
{
    public static async Task Main(string[] args)
    {
        Serilog.Core.Logger logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console()
            .WriteTo.File(
                path: "log/log-.log",
                rollingInterval: RollingInterval.Year,
                retainedFileCountLimit: 5)
            .CreateLogger();

        try
        {
            using ILoggerFactory factory = LoggerFactory.Create(builder =>
                builder.AddSerilog(logger)
            );

            logger.Information("Elite Dangerous BGS Tick Monitor");

            using CancellationTokenSource cts = new();
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };
            using TickMonitor tickMonitor = new(new TickMonitorConfig()
            {
                Logger = factory.CreateLogger<TickMonitor>()
            });
            await tickMonitor.StartAsync(cts.Token);
        }
    #if !DEBUG
        catch (Exception e)
        {
            logger.Fatal(e, "Application terminated unexpectedly");
            Environment.ExitCode = 1;
        }
    #endif
        finally
        {
            logger.Dispose();
        }
    }
}
