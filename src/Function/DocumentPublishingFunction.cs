using System.Text.Json;
using DocumentPublishing.Shared.Events;
using DocumentPublishing.Shared.SharePoint;
using DocumentPublishing.Shared.Sitecore;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace DocumentPublishing.Function;

public sealed class DocumentPublishingFunction
{
    private readonly ISharePointClient _sharePoint;
    private readonly ISitecoreClient _sitecore;
    private readonly ILogger<DocumentPublishingFunction> _log;

    public DocumentPublishingFunction(
        ISharePointClient sharePoint,
        ISitecoreClient sitecore,
        ILogger<DocumentPublishingFunction> log)
    {
        _sharePoint = sharePoint;
        _sitecore = sitecore;
        _log = log;
    }

    [Function(nameof(DocumentPublishingFunction))]
    public async Task Run(
        [ServiceBusTrigger(
            topicName: "%ServiceBus:TopicName%",
            subscriptionName: "%ServiceBus:SubscriptionName%",
            Connection = "ServiceBusConnection")]
        string body,
        FunctionContext context)
    {
        var ct = context.CancellationToken;

        var evt = JsonSerializer.Deserialize<SharePointListUpdatedEvent>(body)
            ?? throw new InvalidOperationException("Service Bus message body was not a valid SharePointListUpdatedEvent.");

        _log.LogInformation(
            "Received {Type} for site {SiteId} drive {DriveId} item {ItemId}",
            evt.Type, evt.Data.SiteId, evt.Data.DriveId, evt.Data.ItemId);

        var metadata = await _sharePoint.GetDriveItemAsync(
            evt.Data.SiteId, evt.Data.DriveId, evt.Data.ItemId, ct);

        await using var content = await _sharePoint.DownloadContentAsync(
            evt.Data.SiteId, evt.Data.DriveId, evt.Data.ItemId, ct);

        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        var upload = new SitecoreUploadRequest
        {
            SourceItemId = metadata.Id,
            FileName = metadata.Name,
            MimeType = metadata.MimeType,
            SizeBytes = bytes.LongLength,
            ContentBase64 = Convert.ToBase64String(bytes),
            Metadata =
            {
                ["sharePointWebUrl"] = metadata.WebUrl,
                ["sharePointLastModified"] = metadata.LastModifiedDateTime.ToString("O"),
                ["sourceEventId"] = evt.Id,
            }
        };

        await _sitecore.UploadAsync(upload, ct);

        _log.LogInformation(
            "Published {FileName} ({Size} bytes) to Sitecore for source item {ItemId}",
            metadata.Name, bytes.LongLength, metadata.Id);
    }
}
