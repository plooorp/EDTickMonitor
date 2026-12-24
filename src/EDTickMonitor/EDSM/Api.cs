using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EDTickMonitor.EDSM;

public class EDSMApiOptions
{
    public Uri BaseAddress { get; set; } = new("https://www.edsm.net/");
}

public class EDSMApi
{
    private readonly HttpClient m_httpClient;

    public EDSMApi(HttpClient httpClient)
    {
        m_httpClient = httpClient;
    }

    public async Task<SystemFactions?> SystemV1Factions(string systemName)
    {
        const string PATH = "/api-system-v1/factions";
        Dictionary<string, string?> queryParams = new()
        {
            ["systemName"] = systemName
        };
        string uri = QueryHelpers.AddQueryString(PATH, queryParams);
        using HttpResponseMessage response = await m_httpClient.GetAsync(uri);
        if (response.IsSuccessStatusCode)
        {
            string json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<SystemFactions>(json);
        }
        return null;
    }
}

public static class EDSMApiServiceCollectionExtensions
{
    public static IServiceCollection AddEDSMApi(
        this IServiceCollection services,
        Action<EDSMApiOptions>? options = null)
    {
        OptionsBuilder<EDSMApiOptions> optionsBuilder = services.AddOptions<EDSMApiOptions>();
        if (options is not null)
            optionsBuilder.Configure(options);
        services.AddHttpClient<EDSMApi>((sp, client) =>
        {
            EDSMApiOptions options = sp.GetRequiredService<IOptions<EDSMApiOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
        });
        return services;
    }
}
