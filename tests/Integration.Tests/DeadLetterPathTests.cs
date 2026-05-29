using Xunit;

namespace DocumentPublishing.Integration.Tests;

[Trait("Category", "Integration")]
public class DeadLetterPathTests : IClassFixture<PipelineFixture>
{
    private readonly PipelineFixture _fixture;

    public DeadLetterPathTests(PipelineFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task UnknownItem_404s_AndEventuallyDeadLetters()
    {
        // Unique itemId so we can correlate this run's dead-letter event.
        // SharePointMock will 404 since the store isn't seeded with it.
        var itemId = $"does-not-exist-{Guid.NewGuid():N}";

        var eventId = await _fixture.PublishEventAsync(
            siteId: "site-default",
            driveId: "drive-default",
            itemId: itemId,
            fileName: "missing.txt");

        var result = await _fixture.PollForCustomEventAsync(
            eventName: "DocumentPublishingDeadLettered",
            eventIdPropertyName: "EventId",
            eventIdValue: eventId,
            timeout: TestEnvironment.DeadLetterPollTimeout,
            pollInterval: TestEnvironment.PollInterval);

        Assert.NotNull(result);
        var row = result!.Rows[0];
        var props = row["Properties"]?.ToString() ?? string.Empty;

        Assert.Contains($"\"ItemId\":\"{itemId}\"", props);
        Assert.Contains("\"DeadLetterReason\"", props);
    }
}
