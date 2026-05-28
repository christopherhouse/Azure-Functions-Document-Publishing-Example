using System.Text.Json.Serialization;

namespace DocumentPublishing.Shared.Events;

/// CloudEvents v1.0 envelope that matches the Microsoft.Graph.ListUpdated shape we
/// publish onto Service Bus. Extra non-standard fields in <see cref="SharePointListUpdatedData"/>
/// (siteId, driveId, itemId, fileName) carry just enough context for the mock pipeline
/// to skip Graph subscription lookup and go straight to the SharePoint mock.
public sealed class SharePointListUpdatedEvent
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("type")]
    public string Type { get; set; } = "Microsoft.Graph.ListUpdated";

    [JsonPropertyName("source")]
    public string Source { get; set; } = "/tenants/mock-tenant/applications/mock-app";

    [JsonPropertyName("subject")]
    public string Subject { get; set; } = "listItem/mock";

    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; set; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("datacontenttype")]
    public string DataContentType { get; set; } = "application/json";

    [JsonPropertyName("specversion")]
    public string SpecVersion { get; set; } = "1.0";

    [JsonPropertyName("data")]
    public SharePointListUpdatedData Data { get; set; } = new();
}

public sealed class SharePointListUpdatedData
{
    [JsonPropertyName("subscriptionId")]
    public string SubscriptionId { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("tenantId")]
    public string TenantId { get; set; } = "mock-tenant";

    [JsonPropertyName("clientState")]
    public string ClientState { get; set; } = "mock-client-state";

    [JsonPropertyName("expirationDateTime")]
    public DateTimeOffset ExpirationDateTime { get; set; } = DateTimeOffset.UtcNow.AddDays(1);

    [JsonPropertyName("resource")]
    public string Resource { get; set; } = "mock-resource";

    [JsonPropertyName("siteUrl")]
    public string SiteUrl { get; set; } = "/sites/mock";

    [JsonPropertyName("webId")]
    public string WebId { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("siteId")]
    public string SiteId { get; set; } = string.Empty;

    [JsonPropertyName("driveId")]
    public string DriveId { get; set; } = string.Empty;

    [JsonPropertyName("itemId")]
    public string ItemId { get; set; } = string.Empty;

    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("resourceData")]
    public ResourceData ResourceData { get; set; } = new();
}

public sealed class ResourceData
{
    [JsonPropertyName("@odata.type")]
    public string OdataType { get; set; } = "#Microsoft.Graph.listItem";
}
