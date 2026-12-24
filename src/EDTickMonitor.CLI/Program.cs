using EDTickMonitor.EDSM;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace EDTickMonitor.CLI;

internal class Program
{
    public static async Task Main(string[] args)
    {
        Serilog.Core.Logger logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File(
                path: "log/log-.log",
                rollingInterval: RollingInterval.Year,
                retainedFileCountLimit: 5)
            .CreateLogger();

        try
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
            builder.Services.AddSerilog(logger);
            builder.Services.AddTickMonitor();

            using IHost host = builder.Build();
            await host.RunAsync();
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
