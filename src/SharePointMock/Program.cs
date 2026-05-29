using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using DocumentPublishing.SharePointMock;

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

builder.Services.AddSingleton<DocumentStore>();

var app = builder.Build();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

app.MapGet("/_seed/catalog", (DocumentStore store) =>
    Results.Ok(store.All.Select(d => new
    {
        siteId = d.Key.SiteId,
        driveId = d.Key.DriveId,
        itemId = d.Key.ItemId,
        name = d.Name,
        mimeType = d.MimeType,
        sizeBytes = d.Content.LongLength,
    })));

app.MapGet("/sites/{siteId}/drives/{driveId}/items/{itemId}",
    (string siteId, string driveId, string itemId, DocumentStore store, ILogger<Program> log) =>
    {
        if (!store.TryGet(siteId, driveId, itemId, out var doc))
        {
            log.LogWarning("SharePoint mock metadata miss: {SiteId}/{DriveId}/{ItemId}", siteId, driveId, itemId);
            return Results.NotFound(new { error = "itemNotFound", siteId, driveId, itemId });
        }

        return Results.Ok(doc.ToDriveItem());
    });

app.MapGet("/sites/{siteId}/drives/{driveId}/items/{itemId}/content",
    (string siteId, string driveId, string itemId, DocumentStore store, ILogger<Program> log) =>
    {
        if (!store.TryGet(siteId, driveId, itemId, out var doc))
        {
            log.LogWarning("SharePoint mock content miss: {SiteId}/{DriveId}/{ItemId}", siteId, driveId, itemId);
            return Results.NotFound(new { error = "itemNotFound", siteId, driveId, itemId });
        }

        return Results.File(doc.Content, doc.MimeType, doc.Name);
    });

app.Run();
