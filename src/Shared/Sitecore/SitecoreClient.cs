using System.Net.Http.Json;

namespace DocumentPublishing.Shared.Sitecore;

public sealed class SitecoreClient : ISitecoreClient
{
    private readonly HttpClient _http;

    public SitecoreClient(HttpClient http)
    {
        _http = http;
    }

    public async Task UploadAsync(SitecoreUploadRequest request, CancellationToken ct)
    {
        var response = await _http.PostAsJsonAsync("/sitecore/api/items", request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }
}
