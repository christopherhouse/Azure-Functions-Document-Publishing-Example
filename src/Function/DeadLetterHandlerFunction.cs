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
        => ProcessAsync(message);

    internal Task ProcessAsync(ServiceBusReceivedMessage message)
    {
        var reason = message.DeadLetterReason ?? "(none)";
        var description = message.DeadLetterErrorDescription ?? "(none)";
        // BinaryData.ToString() throws on a zero-byte backing buffer instead of returning ""; guard.
        var body = message.Body is { } bd && bd.ToMemory().Length > 0
            ? bd.ToString()
            : string.Empty;

        _log.LogError(
            "Dead-lettered message {MessageId} (delivery {DeliveryCount}): {Reason} — {Description}. Body: {Body}",
            message.MessageId, message.DeliveryCount, reason, description, body);

        var props = new Dictionary<string, string>
        {
            ["DeadLetterReason"] = reason,
            ["DeadLetterErrorDescription"] = description,
            ["MessageId"] = message.MessageId ?? string.Empty,
            ["DeliveryCount"] = message.DeliveryCount.ToString(),
            ["EnqueuedTime"] = message.EnqueuedTime.ToString("O"),
            ["ContentType"] = message.ContentType ?? string.Empty,
            ["Subject"] = message.Subject ?? string.Empty,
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
