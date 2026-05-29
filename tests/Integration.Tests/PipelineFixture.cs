using System.Diagnostics;
using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using DocumentPublishing.Shared.Events;
using Xunit;

namespace DocumentPublishing.Integration.Tests;

/// Shared resources for the integration suite: SB client (DefaultAzureCredential),
/// LAWS query client, and a single ActivityListener so trace context propagates.
public sealed class PipelineFixture : IAsyncLifetime
{
    public ServiceBusClient ServiceBus { get; private set; } = default!;
    public ServiceBusSender Sender { get; private set; } = default!;
    public LogsQueryClient Logs { get; private set; } = default!;
    public ActivitySource Activity { get; } = new("DocumentPublishing.Integration.Tests");

    private ActivityListener? _listener;

    public Task InitializeAsync()
    {
        var credential = new DefaultAzureCredential();
        ServiceBus = new ServiceBusClient(TestEnvironment.ServiceBusNamespace, credential);
        Sender = ServiceBus.CreateSender(TestEnvironment.ServiceBusTopic);
        Logs = new LogsQueryClient(credential);

        _listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(_listener);

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _listener?.Dispose();
        await Sender.DisposeAsync();
        await ServiceBus.DisposeAsync();
    }

    public async Task<string> PublishEventAsync(
        string siteId,
        string driveId,
        string itemId,
        string fileName)
    {
        using var activity = Activity.StartActivity("PublishIntegrationEvent", ActivityKind.Producer);

        var evt = new SharePointListUpdatedEvent
        {
            Subject = $"listItem/{itemId}",
            Data = new SharePointListUpdatedData
            {
                SiteId = siteId,
                DriveId = driveId,
                ItemId = itemId,
                FileName = fileName,
                Resource = $"sites/{siteId}/drives/{driveId}/items/{itemId}",
                SiteUrl = $"/sites/{siteId}",
            },
        };

        var message = new ServiceBusMessage(JsonSerializer.Serialize(evt))
        {
            ContentType = "application/cloudevents+json",
            MessageId = evt.Id,
            Subject = evt.Subject,
        };

        if (System.Diagnostics.Activity.Current is { } current)
        {
            message.ApplicationProperties["Diagnostic-Id"] = current.Id!;
            message.ApplicationProperties["traceparent"] = current.Id!;
        }

        await Sender.SendMessageAsync(message);
        return evt.Id;
    }

    public async Task<LogsTable?> PollForCustomEventAsync(
        string eventName,
        string eventIdPropertyName,
        string eventIdValue,
        TimeSpan timeout,
        TimeSpan pollInterval)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        var query = $@"
AppEvents
| where Name == '{eventName}'
| where Properties['{eventIdPropertyName}'] == '{eventIdValue}'
| project TimeGenerated, Name, Properties, Measurements
| order by TimeGenerated desc
| take 1";

        var queryWindow = TimeSpan.FromMinutes(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var response = await Logs.QueryWorkspaceAsync(
                TestEnvironment.LogAnalyticsWorkspaceId,
                query,
                new QueryTimeRange(queryWindow));

            var table = response.Value.Table;
            if (table.Rows.Count > 0)
            {
                return table;
            }

            await Task.Delay(pollInterval);
        }

        return null;
    }
}
