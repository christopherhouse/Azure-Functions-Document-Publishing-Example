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

string siteId = config["Event:SiteId"] ?? Guid.NewGuid().ToString();
string driveId = config["Event:DriveId"] ?? Guid.NewGuid().ToString();
string itemId = config["Event:ItemId"] ?? Guid.NewGuid().ToString();
string fileName = config["Event:FileName"] ?? $"document-{itemId}.txt";

if (string.IsNullOrWhiteSpace(fqdn) && string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Provide either --ServiceBus:Namespace (managed identity) or --ServiceBus:ConnectionString (emulator).");
    return 1;
}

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

var json = JsonSerializer.Serialize(evt, new JsonSerializerOptions { WriteIndented = false });
var message = new ServiceBusMessage(json)
{
    ContentType = "application/cloudevents+json",
    MessageId = evt.Id,
    Subject = evt.Subject,
};

await sender.SendMessageAsync(message);

Console.WriteLine($"Published event {evt.Id} to {topic}");
Console.WriteLine($"  siteId={siteId}");
Console.WriteLine($"  driveId={driveId}");
Console.WriteLine($"  itemId={itemId}");
Console.WriteLine($"  fileName={fileName}");

return 0;
