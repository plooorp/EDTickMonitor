using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace EDTickMonitor.EDSM;

public class EDSMApi : IDisposable
{
    public const string BASE_URI = "https://www.edsm.net/";
    private readonly HttpClient m_httpClient;

    public EDSMApi()
    {
        m_httpClient = new HttpClient()
        {
            BaseAddress = new Uri(BASE_URI)
        };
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

    public void Dispose()
    {
        m_httpClient.Dispose();
    }
}
