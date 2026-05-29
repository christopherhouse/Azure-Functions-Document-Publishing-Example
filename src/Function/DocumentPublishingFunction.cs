using System.Diagnostics;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using DocumentPublishing.Shared.Events;
using DocumentPublishing.Shared.SharePoint;
using DocumentPublishing.Shared.Sitecore;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace DocumentPublishing.Function;

public sealed class DocumentPublishingFunction
{
    private readonly ISharePointClient _sharePoint;
    private readonly ISitecoreClient _sitecore;
    private readonly TelemetryClient _telemetry;
    private readonly ILogger<DocumentPublishingFunction> _log;

    public DocumentPublishingFunction(
        ISharePointClient sharePoint,
        ISitecoreClient sitecore,
        TelemetryClient telemetry,
        ILogger<DocumentPublishingFunction> log)
    {
        _sharePoint = sharePoint;
        _sitecore = sitecore;
        _telemetry = telemetry;
        _log = log;
    }

    [Function(nameof(DocumentPublishingFunction))]
    public Task Run(
        [ServiceBusTrigger(
            topicName: "%ServiceBus:TopicName%",
            subscriptionName: "%ServiceBus:SubscriptionName%",
            Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        FunctionContext context)
    {
        var body = message.Body?.ToString() ?? string.Empty;
        return ProcessAsync(
            body: body,
            messageId: message.MessageId,
            deliveryCount: message.DeliveryCount,
            enqueuedTime: message.EnqueuedTime,
            ct: context.CancellationToken);
    }

    internal async Task ProcessAsync(
        string body,
        string? messageId,
        int deliveryCount,
        DateTimeOffset enqueuedTime,
        CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();

        var evt = JsonSerializer.Deserialize<SharePointListUpdatedEvent>(body)
            ?? throw new InvalidOperationException("Service Bus message body was not a valid SharePointListUpdatedEvent.");

        // Tag the active function span (created by the Functions Worker AI extension) with
        // SharePoint dimensions so the end-to-end map carries them through.
        var currentActivity = Activity.Current;
        currentActivity?.SetTag("sharepoint.siteId", evt.Data.SiteId);
        currentActivity?.SetTag("sharepoint.driveId", evt.Data.DriveId);
        currentActivity?.SetTag("sharepoint.itemId", evt.Data.ItemId);
        currentActivity?.SetTag("event.id", evt.Id);
        currentActivity?.SetTag("messaging.servicebus.message_id", messageId);
        currentActivity?.SetTag("messaging.servicebus.delivery_count", deliveryCount);

        _log.LogInformation(
            "Received {Type} (messageId {MessageId}, delivery {DeliveryCount}) for site {SiteId} drive {DriveId} item {ItemId}",
            evt.Type, messageId, deliveryCount, evt.Data.SiteId, evt.Data.DriveId, evt.Data.ItemId);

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

        stopwatch.Stop();

        var enqueueLatencyMs = enqueuedTime == default
            ? 0d
            : (DateTimeOffset.UtcNow - enqueuedTime).TotalMilliseconds;

        _log.LogInformation(
            "Published {FileName} ({Size} bytes) to Sitecore for source item {ItemId} in {DurationMs}ms (enqueueLatency {EnqueueMs}ms, delivery {DeliveryCount})",
            metadata.Name, bytes.LongLength, metadata.Id, stopwatch.ElapsedMilliseconds, enqueueLatencyMs, deliveryCount);

        var properties = new Dictionary<string, string>
        {
            ["EventId"] = evt.Id,
            ["EventType"] = evt.Type,
            ["SiteId"] = evt.Data.SiteId,
            ["DriveId"] = evt.Data.DriveId,
            ["ItemId"] = evt.Data.ItemId,
            ["FileName"] = metadata.Name,
            ["MimeType"] = metadata.MimeType,
            ["MessageId"] = messageId ?? string.Empty,
            ["DeliveryCount"] = deliveryCount.ToString(),
        };
        var metrics = new Dictionary<string, double>
        {
            ["sizeBytes"] = bytes.LongLength,
            ["durationMs"] = stopwatch.Elapsed.TotalMilliseconds,
            ["enqueueLatencyMs"] = enqueueLatencyMs,
        };
        _telemetry.TrackEvent("DocumentPublished", properties, metrics);
    }
}
