using System.Text;
using System.Text.Json;
using System.Threading;
using Azure.Messaging.ServiceBus;
using DocumentPublishing.Function;
using DocumentPublishing.Shared.Events;
using DocumentPublishing.Shared.SharePoint;
using DocumentPublishing.Shared.Sitecore;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DocumentPublishing.Function.Tests;

public class DocumentPublishingFunctionTests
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

    private static SharePointListUpdatedEvent SampleEvent(
        string siteId = "site-1",
        string driveId = "drive-1",
        string itemId = "item-1",
        string fileName = "quarterly-report.pdf") => new()
        {
            Id = "evt-123",
            Subject = $"listItem/{itemId}",
            Data = new SharePointListUpdatedData
            {
                SiteId = siteId,
                DriveId = driveId,
                ItemId = itemId,
                FileName = fileName,
            },
        };

    private static (DocumentPublishingFunction fn, ISharePointClient sp, ISitecoreClient sc, CapturingChannel channel) BuildFunction()
    {
        var sp = Substitute.For<ISharePointClient>();
        var sc = Substitute.For<ISitecoreClient>();
        var channel = new CapturingChannel();
        var tc = new TelemetryClient(new TelemetryConfiguration { TelemetryChannel = channel });
        var fn = new DocumentPublishingFunction(sp, sc, tc, NullLogger<DocumentPublishingFunction>.Instance);
        return (fn, sp, sc, channel);
    }

    private static ServiceBusReceivedMessage Msg(
        SharePointListUpdatedEvent evt,
        string? messageId = "msg-1",
        int deliveryCount = 1,
        DateTimeOffset enqueuedTime = default)
        => ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromString(JsonSerializer.Serialize(evt)),
            messageId: messageId,
            deliveryCount: deliveryCount,
            enqueuedTime: enqueuedTime);

    private static ServiceBusReceivedMessage RawMsg(
        string body,
        string? messageId = "msg-1",
        int deliveryCount = 1)
        => ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromString(body),
            messageId: messageId,
            deliveryCount: deliveryCount);

    [Fact]
    public async Task Run_FetchesMetadataAndContent_FromCorrectSharePointIds()
    {
        var (fn, sp, sc, _) = BuildFunction();
        var evt = SampleEvent(siteId: "site-A", driveId: "drive-B", itemId: "item-C");

        sp.GetDriveItemAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>())
            .Returns(new DriveItem { Id = "item-C", Name = "doc.txt", MimeType = "text/plain" });
        sp.DownloadContentAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>())
            .Returns(new MemoryStream(Encoding.UTF8.GetBytes("hello")));

        await fn.ProcessAsync(Msg(evt), CancellationToken.None);

        await sp.Received(1).GetDriveItemAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>());
        await sp.Received(1).DownloadContentAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_UploadsToSitecore_WithBase64ContentAndMetadata()
    {
        var (fn, sp, sc, _) = BuildFunction();
        var bytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 };
        var modified = new DateTimeOffset(2026, 4, 15, 12, 30, 0, TimeSpan.Zero);

        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem
            {
                Id = "item-1",
                Name = "report.pdf",
                MimeType = "application/pdf",
                Size = bytes.Length,
                WebUrl = "https://contoso.sharepoint.com/sites/x/report.pdf",
                LastModifiedDateTime = modified,
            });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(bytes));

        SitecoreUploadRequest? captured = null;
        await sc.UploadAsync(
            Arg.Do<SitecoreUploadRequest>(r => captured = r),
            Arg.Any<CancellationToken>());

        await fn.ProcessAsync(Msg(SampleEvent()), CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal("item-1", captured!.SourceItemId);
        Assert.Equal("report.pdf", captured.FileName);
        Assert.Equal("application/pdf", captured.MimeType);
        Assert.Equal(bytes.LongLength, captured.SizeBytes);
        Assert.Equal(Convert.ToBase64String(bytes), captured.ContentBase64);
        Assert.Equal("https://contoso.sharepoint.com/sites/x/report.pdf", captured.Metadata["sharePointWebUrl"]);
        Assert.Equal(modified.ToString("O"), captured.Metadata["sharePointLastModified"]);
        Assert.Equal("evt-123", captured.Metadata["sourceEventId"]);
        Assert.Equal("SharePoint", captured.SourceSystem);
    }

    [Fact]
    public async Task Run_Throws_WhenBodyIsNotJson()
    {
        var (fn, _, _, _) = BuildFunction();

        await Assert.ThrowsAnyAsync<JsonException>(
            async () => await fn.ProcessAsync(RawMsg("not-json"), CancellationToken.None));
    }

    [Fact]
    public async Task Run_PropagatesSharePointFailure()
    {
        var (fn, sp, sc, _) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs<DriveItem>(_ => throw new HttpRequestException("404"));

        await Assert.ThrowsAsync<HttpRequestException>(
            async () => await fn.ProcessAsync(Msg(SampleEvent()), CancellationToken.None));

        await sc.DidNotReceiveWithAnyArgs().UploadAsync(default!, default);
    }

    [Fact]
    public async Task Run_PropagatesSitecoreFailure_AfterSharePointSucceeds()
    {
        var (fn, sp, sc, _) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem { Id = "i", Name = "f", MimeType = "text/plain" });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(new byte[] { 1, 2, 3 }));

        sc.UploadAsync(default!, default)
            .ReturnsForAnyArgs<Task>(_ => throw new HttpRequestException("503"));

        await Assert.ThrowsAsync<HttpRequestException>(
            async () => await fn.ProcessAsync(Msg(SampleEvent()), CancellationToken.None));
    }

    [Fact]
    public async Task Run_EmitsDocumentPublishedEvent_WithSharePointDimensionsAndMetrics()
    {
        var (fn, sp, sc, channel) = BuildFunction();
        var bytes = Encoding.UTF8.GetBytes("payload-bytes");

        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem
            {
                Id = "item-1",
                Name = "report.pdf",
                MimeType = "application/pdf",
                Size = bytes.Length,
            });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(bytes));

        await fn.ProcessAsync(
            Msg(SampleEvent(siteId: "site-A", driveId: "drive-B", itemId: "item-C"),
                messageId: "sb-msg-007",
                deliveryCount: 3),
            CancellationToken.None);

        var evt = Assert.Single(channel.Sent.OfType<EventTelemetry>());
        Assert.Equal("DocumentPublished", evt.Name);
        Assert.Equal("evt-123", evt.Properties["EventId"]);
        Assert.Equal("Microsoft.Graph.ListUpdated", evt.Properties["EventType"]);
        Assert.Equal("site-A", evt.Properties["SiteId"]);
        Assert.Equal("drive-B", evt.Properties["DriveId"]);
        Assert.Equal("item-C", evt.Properties["ItemId"]);
        Assert.Equal("report.pdf", evt.Properties["FileName"]);
        Assert.Equal("application/pdf", evt.Properties["MimeType"]);
        Assert.Equal("sb-msg-007", evt.Properties["MessageId"]);
        Assert.Equal("3", evt.Properties["DeliveryCount"]);
        Assert.Equal(bytes.LongLength, evt.Metrics["sizeBytes"]);
        Assert.True(evt.Metrics["durationMs"] >= 0);
        Assert.Contains("enqueueLatencyMs", evt.Metrics.Keys);
    }

    [Fact]
    public async Task Run_DoesNotEmitEvent_WhenSitecoreFails()
    {
        var (fn, sp, sc, channel) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem { Id = "i", Name = "f", MimeType = "text/plain" });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(new byte[] { 1 }));
        sc.UploadAsync(default!, default)
            .ReturnsForAnyArgs<Task>(_ => throw new HttpRequestException("503"));

        await Assert.ThrowsAsync<HttpRequestException>(
            async () => await fn.ProcessAsync(Msg(SampleEvent()), CancellationToken.None));

        Assert.Empty(channel.Sent.OfType<EventTelemetry>());
    }

    [Fact]
    public async Task Run_TagsCurrentActivity_WithSharePointDimensions()
    {
        var (fn, sp, sc, _) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem { Id = "item-tagged", Name = "f.txt", MimeType = "text/plain" });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(new byte[] { 1, 2 }));

        using var listener = new System.Diagnostics.ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref System.Diagnostics.ActivityCreationOptions<System.Diagnostics.ActivityContext> _) =>
                System.Diagnostics.ActivitySamplingResult.AllDataAndRecorded,
        };
        System.Diagnostics.ActivitySource.AddActivityListener(listener);
        using var source = new System.Diagnostics.ActivitySource("DocumentPublishing.Tests");
        using var activity = source.StartActivity("FunctionInvocation");
        Assert.NotNull(activity);

        await fn.ProcessAsync(
            Msg(SampleEvent(siteId: "tag-site", driveId: "tag-drive", itemId: "tag-item"),
                messageId: "msg-tag-1",
                deliveryCount: 2),
            CancellationToken.None);

        var tags = activity!.TagObjects.ToDictionary(t => t.Key, t => t.Value?.ToString());
        Assert.Equal("tag-site", tags["sharepoint.siteId"]);
        Assert.Equal("tag-drive", tags["sharepoint.driveId"]);
        Assert.Equal("tag-item", tags["sharepoint.itemId"]);
        Assert.Equal("evt-123", tags["event.id"]);
        Assert.Equal("msg-tag-1", tags["messaging.servicebus.message_id"]);
        Assert.Equal("2", tags["messaging.servicebus.delivery_count"]);
    }
}
