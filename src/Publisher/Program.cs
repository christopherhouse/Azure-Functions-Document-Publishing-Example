using System.Diagnostics;
using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using DocumentPublishing.Shared.Events;
using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

string? fqdn = config["ServiceBus:Namespace"];
string? connectionString = config["ServiceBus:ConnectionString"];
string topic = config["ServiceBus:Topic"] ?? "sbt-sharepoint-events";

// Default to the SharePointMock's seeded "welcome.txt" sample so a no-arg
// publisher invocation flows end-to-end. Override any of these to publish
// other seeded items (see `GET /_seed/catalog` on the mock) or to test 404s.
string siteId = config["Event:SiteId"] ?? "site-default";
string driveId = config["Event:DriveId"] ?? "drive-default";
string itemId = config["Event:ItemId"] ?? "item-default";
string fileName = config["Event:FileName"] ?? "welcome.txt";

if (string.IsNullOrWhiteSpace(fqdn) && string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Provide either --ServiceBus:Namespace (managed identity) or --ServiceBus:ConnectionString (emulator).");
    return 1;
}

// Listener must be registered before the ActivitySource is used or Activity.Current stays null.
using var listener = new ActivityListener
{
    ShouldListenTo = _ => true,
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
    SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
};
ActivitySource.AddActivityListener(listener);

using var activitySource = new ActivitySource("DocumentPublishing.Publisher");
using var rootActivity = activitySource.StartActivity("PublishSharePointEvent", ActivityKind.Producer);
rootActivity?.SetTag("messaging.system", "servicebus");
rootActivity?.SetTag("messaging.destination.name", topic);
rootActivity?.SetTag("sharepoint.siteId", siteId);
rootActivity?.SetTag("sharepoint.driveId", driveId);
rootActivity?.SetTag("sharepoint.itemId", itemId);
rootActivity?.SetTag("sharepoint.fileName", fileName);

await using ServiceBusClient client = !string.IsNullOrWhiteSpace(connectionString)
    ? new ServiceBusClient(connectionString)
    : new ServiceBusClient(fqdn!, new DefaultAzureCredential());

await using var sender = client.CreateSender(topic);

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
rootActivity?.SetTag("event.id", evt.Id);

var json = JsonSerializer.Serialize(evt, new JsonSerializerOptions { WriteIndented = false });
var message = new ServiceBusMessage(json)
{
    ContentType = "application/cloudevents+json",
    MessageId = evt.Id,
    Subject = evt.Subject,
};

// Propagate W3C trace context onto the message so the Function continues the same operation.
// Functions Worker + App Insights reads "Diagnostic-Id" / "traceparent" from ApplicationProperties.
if (Activity.Current is { } current)
{
    message.ApplicationProperties["Diagnostic-Id"] = current.Id!;
    message.ApplicationProperties["traceparent"] = current.Id!;
    if (!string.IsNullOrEmpty(current.TraceStateString))
    {
        message.ApplicationProperties["tracestate"] = current.TraceStateString;
    }
}

await sender.SendMessageAsync(message);

Console.WriteLine($"Published event {evt.Id} to {topic}");
Console.WriteLine($"  siteId={siteId}");
Console.WriteLine($"  driveId={driveId}");
Console.WriteLine($"  itemId={itemId}");
Console.WriteLine($"  fileName={fileName}");
if (rootActivity is not null)
{
    Console.WriteLine($"  traceId={rootActivity.TraceId} spanId={rootActivity.SpanId}");
}

return 0;
