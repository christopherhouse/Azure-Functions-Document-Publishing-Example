using System.Text.Json.Serialization;

namespace DocumentPublishing.Shared.Sitecore;

public sealed class SitecoreUploadRequest
{
    [JsonPropertyName("sourceSystem")]
    public string SourceSystem { get; set; } = "SharePoint";

    [JsonPropertyName("sourceItemId")]
    public string SourceItemId { get; set; } = string.Empty;

    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("mimeType")]
    public string MimeType { get; set; } = "application/octet-stream";

    [JsonPropertyName("sizeBytes")]
    public long SizeBytes { get; set; }

    [JsonPropertyName("contentBase64")]
    public string ContentBase64 { get; set; } = string.Empty;

    [JsonPropertyName("metadata")]
    public Dictionary<string, string> Metadata { get; set; } = new();
}
