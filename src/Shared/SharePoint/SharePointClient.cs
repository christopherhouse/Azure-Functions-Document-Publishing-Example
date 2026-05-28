using System.Net.Http.Json;

namespace DocumentPublishing.Shared.SharePoint;

public sealed class SharePointClient : ISharePointClient
{
    private readonly HttpClient _http;

    public SharePointClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<DriveItem> GetDriveItemAsync(string siteId, string driveId, string itemId, CancellationToken ct)
    {
        var path = $"/sites/{siteId}/drives/{driveId}/items/{itemId}";
        var item = await _http.GetFromJsonAsync<DriveItem>(path, ct).ConfigureAwait(false);
        return item ?? throw new InvalidOperationException($"SharePoint returned no metadata for item {itemId}.");
    }

    public async Task<Stream> DownloadContentAsync(string siteId, string driveId, string itemId, CancellationToken ct)
    {
        var path = $"/sites/{siteId}/drives/{driveId}/items/{itemId}/content";
        var response = await _http.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
    }
}
