using EDTickMonitor.EDSM;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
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
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
            builder.Services.AddSerilog(logger);
            builder.Services.AddOptions<EDSMApiOptions>();
            builder.Services.AddHttpClient<EDSMApi>((sp, client) =>
            {
                EDSMApiOptions options = sp.GetRequiredService<IOptions<EDSMApiOptions>>().Value;
                client.BaseAddress = options.BaseAddress;
            });
            builder.Services.AddHostedService<TickMonitor>();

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
