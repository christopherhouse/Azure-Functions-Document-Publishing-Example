using Xunit;

namespace DocumentPublishing.Integration.Tests;

[Trait("Category", "Integration")]
public class HappyPathTests : IClassFixture<PipelineFixture>
{
    private readonly PipelineFixture _fixture;

    public HappyPathTests(PipelineFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task SeededItem_PublishesEnd_To_End_And_EmitsDocumentPublished()
    {
        // SharePointMock's DocumentStore seeds welcome.txt at this tuple.
        var eventId = await _fixture.PublishEventAsync(
            siteId: "site-default",
            driveId: "drive-default",
            itemId: "item-default",
            fileName: "welcome.txt");

        var result = await _fixture.PollForCustomEventAsync(
            eventName: "DocumentPublished",
            eventIdPropertyName: "EventId",
            eventIdValue: eventId,
            timeout: TestEnvironment.PollTimeout,
            pollInterval: TestEnvironment.PollInterval);

        Assert.NotNull(result);
        var row = result!.Rows[0];
        var props = row["Properties"]?.ToString() ?? string.Empty;

        Assert.Contains("\"SiteId\":\"site-default\"", props);
        Assert.Contains("\"DriveId\":\"drive-default\"", props);
        Assert.Contains("\"ItemId\":\"item-default\"", props);
        Assert.Contains("\"FileName\":\"welcome.txt\"", props);
    }
}
