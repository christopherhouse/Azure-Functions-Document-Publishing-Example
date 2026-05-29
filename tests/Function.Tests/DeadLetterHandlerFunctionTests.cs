using System.Text.Json;
using Azure.Messaging.ServiceBus;
using DocumentPublishing.Function;
using DocumentPublishing.Shared.Events;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DocumentPublishing.Function.Tests;

public class DeadLetterHandlerFunctionTests
{
    private sealed class CapturingChannel : ITelemetryChannel
    {
        public List<ITelemetry> Sent { get; } = new();
        public bool? DeveloperMode { get; set; }
        public string? EndpointAddress { get; set; }
        public void Send(ITelemetry item) => Sent.Add(item);
        public void Flush() { }
        public void Dispose() { }
    }

    private static (DeadLetterHandlerFunction fn, CapturingChannel channel) Build()
    {
        var channel = new CapturingChannel();
        var config = new TelemetryConfiguration { TelemetryChannel = channel };
        var tc = new TelemetryClient(config);
        var fn = new DeadLetterHandlerFunction(tc, NullLogger<DeadLetterHandlerFunction>.Instance);
        return (fn, channel);
    }

    private static ServiceBusReceivedMessage DlqMsg(
        string body = "{}",
        string? reason = "MaxDeliveryCountExceeded",
        string? description = "Message delivery count exceeded the maximum allowed.",
        string? messageId = "msg-1",
        int deliveryCount = 11,
        string? contentType = "application/json",
        string? subject = "listItem/item-1",
        DateTimeOffset? enqueuedTime = null)
    {
        // DeadLetterReason and DeadLetterErrorDescription on ServiceBusReceivedMessage
        // are surfaced from the underlying broker properties with these keys — the
        // model factory doesn't expose them as direct parameters.
        var props = new Dictionary<string, object>();
        if (reason is not null) props["DeadLetterReason"] = reason;
        if (description is not null) props["DeadLetterErrorDescription"] = description;

        return ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromString(body),
            messageId: messageId,
            deliveryCount: deliveryCount,
            enqueuedTime: enqueuedTime ?? new DateTimeOffset(2026, 5, 28, 12, 0, 0, TimeSpan.Zero),
            contentType: contentType,
            subject: subject,
            properties: props);
    }

    private static EventTelemetry SingleEvent(CapturingChannel channel)
    {
        var evt = Assert.Single(channel.Sent.OfType<EventTelemetry>());
        Assert.Equal("DocumentPublishingDeadLettered", evt.Name);
        return evt;
    }

    [Fact]
    public async Task Process_EmitsCustomEvent_WithDeadLetterReasonAndDescription()
    {
        var (fn, channel) = Build();

        await fn.ProcessAsync(DlqMsg());

        var evt = SingleEvent(channel);
        Assert.Equal("MaxDeliveryCountExceeded", evt.Properties["DeadLetterReason"]);
        Assert.Equal("Message delivery count exceeded the maximum allowed.", evt.Properties["DeadLetterErrorDescription"]);
        Assert.Equal("msg-1", evt.Properties["MessageId"]);
        Assert.Equal("11", evt.Properties["DeliveryCount"]);
        Assert.Equal("application/json", evt.Properties["ContentType"]);
        Assert.Equal("listItem/item-1", evt.Properties["Subject"]);
    }

    [Fact]
    public async Task Process_EnrichesEvent_WhenBodyIsValidSharePointEvent()
    {
        var (fn, channel) = Build();
        var sourceEvent = new SharePointListUpdatedEvent
        {
            Id = "evt-99",
            Subject = "listItem/item-X",
            Data = new SharePointListUpdatedData
            {
                SiteId = "site-X",
                DriveId = "drive-X",
                ItemId = "item-X",
                FileName = "poisoned.pdf",
            },
        };
        var body = JsonSerializer.Serialize(sourceEvent);

        await fn.ProcessAsync(DlqMsg(body: body));

        var evt = SingleEvent(channel);
        Assert.Equal("evt-99", evt.Properties["EventId"]);
        Assert.Equal("Microsoft.Graph.ListUpdated", evt.Properties["EventType"]);
        Assert.Equal("site-X", evt.Properties["SiteId"]);
        Assert.Equal("drive-X", evt.Properties["DriveId"]);
        Assert.Equal("item-X", evt.Properties["ItemId"]);
        Assert.Equal("poisoned.pdf", evt.Properties["FileName"]);
    }

    [Fact]
    public async Task Process_DoesNotThrow_WhenBodyIsNotJson()
    {
        var (fn, channel) = Build();

        await fn.ProcessAsync(DlqMsg(body: "not-json-at-all"));

        var evt = SingleEvent(channel);
        Assert.False(evt.Properties.ContainsKey("EventId"));
        Assert.False(evt.Properties.ContainsKey("SiteId"));
        Assert.Equal("15", evt.Properties["BodyLength"]);
    }

    [Fact]
    public async Task Process_HandlesNullReasonAndDescription_Gracefully()
    {
        var (fn, channel) = Build();

        await fn.ProcessAsync(DlqMsg(reason: null, description: null));

        var evt = SingleEvent(channel);
        Assert.Equal("(none)", evt.Properties["DeadLetterReason"]);
        Assert.Equal("(none)", evt.Properties["DeadLetterErrorDescription"]);
    }

    [Fact]
    public async Task Process_HandlesEmptyBody_Gracefully()
    {
        var (fn, channel) = Build();

        await fn.ProcessAsync(DlqMsg(body: ""));

        var evt = SingleEvent(channel);
        Assert.Equal("0", evt.Properties["BodyLength"]);
        Assert.False(evt.Properties.ContainsKey("EventId"));
    }
}
