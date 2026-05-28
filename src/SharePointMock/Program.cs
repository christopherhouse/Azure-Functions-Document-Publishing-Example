using System.Text;
using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using DocumentPublishing.Shared.SharePoint;

var builder = WebApplication.CreateBuilder(args);

var aiConnString = builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];
if (!string.IsNullOrWhiteSpace(aiConnString))
{
    var clientId = Environment.GetEnvironmentVariable("AZURE_CLIENT_ID");
    TokenCredential credential = string.IsNullOrWhiteSpace(clientId)
        ? new DefaultAzureCredential()
        : new ManagedIdentityCredential(clientId);

    builder.Services.AddOpenTelemetry().UseAzureMonitor(o =>
    {
        o.ConnectionString = aiConnString;
        o.Credential = credential;
    });
}

var app = builder.Build();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

app.MapGet("/sites/{siteId}/drives/{driveId}/items/{itemId}", (string siteId, string driveId, string itemId) =>
{
    var item = new DriveItem
    {
        Id = itemId,
        Name = $"document-{itemId}.txt",
        Size = 0,
        MimeType = "text/plain",
        WebUrl = $"https://contoso.sharepoint.com/sites/{siteId}/drives/{driveId}/items/{itemId}",
        LastModifiedDateTime = DateTimeOffset.UtcNow,
    };

    var content = Encoding.UTF8.GetBytes($"Mock SharePoint document\nSite: {siteId}\nDrive: {driveId}\nItem: {itemId}\nGenerated: {DateTimeOffset.UtcNow:O}\n");
    item.Size = content.LongLength;

    return Results.Ok(item);
});

app.MapGet("/sites/{siteId}/drives/{driveId}/items/{itemId}/content", (string siteId, string driveId, string itemId) =>
{
    var content = Encoding.UTF8.GetBytes($"Mock SharePoint document\nSite: {siteId}\nDrive: {driveId}\nItem: {itemId}\nGenerated: {DateTimeOffset.UtcNow:O}\n");
    return Results.File(content, "text/plain", $"document-{itemId}.txt");
});

app.Run();
