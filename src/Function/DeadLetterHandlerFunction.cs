using System.Text.Json;
using Azure.Messaging.ServiceBus;
using DocumentPublishing.Shared.Events;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace DocumentPublishing.Function;

public sealed class DeadLetterHandlerFunction
{
    private readonly TelemetryClient _telemetry;
    private readonly ILogger<DeadLetterHandlerFunction> _log;

    public DeadLetterHandlerFunction(
        TelemetryClient telemetry,
        ILogger<DeadLetterHandlerFunction> log)
    {
        _telemetry = telemetry;
        _log = log;
    }

    [Function(nameof(DeadLetterHandlerFunction))]
    public Task Run(
        [ServiceBusTrigger(
            topicName: "%ServiceBus:TopicName%",
            subscriptionName: "%ServiceBus:SubscriptionName%/$DeadLetterQueue",
            Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        FunctionContext context)
    {
        return ProcessAsync(
            body: message.Body?.ToString() ?? string.Empty,
            deadLetterReason: message.DeadLetterReason,
            deadLetterErrorDescription: message.DeadLetterErrorDescription,
            messageId: message.MessageId,
            deliveryCount: message.DeliveryCount,
            enqueuedTime: message.EnqueuedTime,
            contentType: message.ContentType,
            subject: message.Subject);
    }

    internal Task ProcessAsync(
        string body,
        string? deadLetterReason,
        string? deadLetterErrorDescription,
        string? messageId,
        int deliveryCount,
        DateTimeOffset enqueuedTime,
        string? contentType,
        string? subject)
    {
        var reason = deadLetterReason ?? "(none)";
        var description = deadLetterErrorDescription ?? "(none)";

        _log.LogError(
            "Dead-lettered message {MessageId} (delivery {DeliveryCount}): {Reason} — {Description}. Body: {Body}",
            messageId, deliveryCount, reason, description, body);

        var props = new Dictionary<string, string>
        {
            ["DeadLetterReason"] = reason,
            ["DeadLetterErrorDescription"] = description,
            ["MessageId"] = messageId ?? string.Empty,
            ["DeliveryCount"] = deliveryCount.ToString(),
            ["EnqueuedTime"] = enqueuedTime.ToString("O"),
            ["ContentType"] = contentType ?? string.Empty,
            ["Subject"] = subject ?? string.Empty,
            ["BodyLength"] = body.Length.ToString(),
        };

        TryEnrichWithEventFields(body, props);

        _telemetry.TrackEvent("DocumentPublishingDeadLettered", props);

        return Task.CompletedTask;
    }

    private static void TryEnrichWithEventFields(string body, IDictionary<string, string> props)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return;
        }

        try
        {
            var evt = JsonSerializer.Deserialize<SharePointListUpdatedEvent>(body);
            if (evt is null)
            {
                return;
            }

            props["EventId"] = evt.Id ?? string.Empty;
            props["EventType"] = evt.Type ?? string.Empty;
            props["SiteId"] = evt.Data?.SiteId ?? string.Empty;
            props["DriveId"] = evt.Data?.DriveId ?? string.Empty;
            props["ItemId"] = evt.Data?.ItemId ?? string.Empty;
            props["FileName"] = evt.Data?.FileName ?? string.Empty;
        }
        catch (JsonException)
        {
        }
    }
}
