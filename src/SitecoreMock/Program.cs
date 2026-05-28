using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using DocumentPublishing.Shared.Sitecore;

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

app.MapPost("/sitecore/api/items", (SitecoreUploadRequest request, ILogger<Program> log) =>
{
    log.LogInformation(
        "Sitecore mock received upload: file={FileName} mime={MimeType} size={Size} sourceItem={SourceItemId}",
        request.FileName, request.MimeType, request.SizeBytes, request.SourceItemId);

    return Results.Ok(new
    {
        sitecoreItemId = Guid.NewGuid().ToString(),
        sourceItemId = request.SourceItemId,
        fileName = request.FileName,
        receivedAt = DateTimeOffset.UtcNow,
    });
});

app.Run();
