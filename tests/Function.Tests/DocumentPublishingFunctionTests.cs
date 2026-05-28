using System.Text;
using System.Text.Json;
using System.Threading;
using DocumentPublishing.Function;
using DocumentPublishing.Shared.Events;
using DocumentPublishing.Shared.SharePoint;
using DocumentPublishing.Shared.Sitecore;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DocumentPublishing.Function.Tests;

public class DocumentPublishingFunctionTests
{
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

    private static (DocumentPublishingFunction fn, ISharePointClient sp, ISitecoreClient sc) BuildFunction()
    {
        var sp = Substitute.For<ISharePointClient>();
        var sc = Substitute.For<ISitecoreClient>();
        var fn = new DocumentPublishingFunction(sp, sc, NullLogger<DocumentPublishingFunction>.Instance);
        return (fn, sp, sc);
    }

    private static FunctionContext Context() => Substitute.For<FunctionContext>();

    [Fact]
    public async Task Run_FetchesMetadataAndContent_FromCorrectSharePointIds()
    {
        var (fn, sp, sc) = BuildFunction();
        var evt = SampleEvent(siteId: "site-A", driveId: "drive-B", itemId: "item-C");

        sp.GetDriveItemAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>())
            .Returns(new DriveItem { Id = "item-C", Name = "doc.txt", MimeType = "text/plain" });
        sp.DownloadContentAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>())
            .Returns(new MemoryStream(Encoding.UTF8.GetBytes("hello")));

        await fn.Run(JsonSerializer.Serialize(evt), Context());

        await sp.Received(1).GetDriveItemAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>());
        await sp.Received(1).DownloadContentAsync("site-A", "drive-B", "item-C", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_UploadsToSitecore_WithBase64ContentAndMetadata()
    {
        var (fn, sp, sc) = BuildFunction();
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

        await fn.Run(JsonSerializer.Serialize(SampleEvent()), Context());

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
        var (fn, _, _) = BuildFunction();

        await Assert.ThrowsAnyAsync<JsonException>(
            async () => await fn.Run("not-json", Context()));
    }

    [Fact]
    public async Task Run_PropagatesSharePointFailure()
    {
        var (fn, sp, sc) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs<DriveItem>(_ => throw new HttpRequestException("404"));

        await Assert.ThrowsAsync<HttpRequestException>(
            async () => await fn.Run(JsonSerializer.Serialize(SampleEvent()), Context()));

        await sc.DidNotReceiveWithAnyArgs().UploadAsync(default!, default);
    }

    [Fact]
    public async Task Run_PropagatesSitecoreFailure_AfterSharePointSucceeds()
    {
        var (fn, sp, sc) = BuildFunction();
        sp.GetDriveItemAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new DriveItem { Id = "i", Name = "f", MimeType = "text/plain" });
        sp.DownloadContentAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new MemoryStream(new byte[] { 1, 2, 3 }));

        sc.UploadAsync(default!, default)
            .ReturnsForAnyArgs<Task>(_ => throw new HttpRequestException("503"));

        await Assert.ThrowsAsync<HttpRequestException>(
            async () => await fn.Run(JsonSerializer.Serialize(SampleEvent()), Context()));
    }
}
