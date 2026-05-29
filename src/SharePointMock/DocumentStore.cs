using System.Text;
using DocumentPublishing.Shared.SharePoint;

namespace DocumentPublishing.SharePointMock;

/// In-memory catalogue of mock SharePoint documents, keyed by (siteId, driveId, itemId).
/// Endpoints look up here instead of synthesising responses from the URL, so the
/// function's "happy path" hits real seeded content and the "missing item" path
/// returns 404 — matching how Graph actually behaves.
public sealed class DocumentStore
{
    private readonly Dictionary<DocumentKey, SeededDocument> _docs;

    public DocumentStore()
    {
        _docs = Seed().ToDictionary(d => d.Key);
    }

    public bool TryGet(string siteId, string driveId, string itemId, out SeededDocument document)
        => _docs.TryGetValue(new DocumentKey(siteId, driveId, itemId), out document!);

    public IReadOnlyCollection<SeededDocument> All => _docs.Values;

    private static IEnumerable<SeededDocument> Seed()
    {
        // Default sample — the publisher CLI's defaults point at this tuple, so a
        // no-arg `publisher` invocation still flows end-to-end through the mock.
        yield return Text(
            siteId: "site-default",
            driveId: "drive-default",
            itemId: "item-default",
            name: "welcome.txt",
            body: "Welcome to the mock SharePoint document publishing pipeline.\n" +
                  "This file is served by SharePointMock.DocumentStore.\n");

        yield return Text(
            siteId: "site-marketing",
            driveId: "drive-collateral",
            itemId: "item-launch-brief",
            name: "launch-brief.md",
            body: "# Product Launch Brief\n\n" +
                  "Stub markdown body. Replace with anything you like for demos.\n");

        // Tiny PDF header + EOF marker so the bytes are at least a valid (empty) PDF.
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n% mock document\n%%EOF\n");
        yield return new SeededDocument(
            Key: new DocumentKey("site-finance", "drive-reports", "item-q1-summary"),
            Name: "q1-summary.pdf",
            MimeType: "application/pdf",
            Content: pdfBytes,
            LastModifiedDateTime: new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero));
    }

    private static SeededDocument Text(string siteId, string driveId, string itemId, string name, string body)
        => new(
            Key: new DocumentKey(siteId, driveId, itemId),
            Name: name,
            MimeType: "text/plain",
            Content: Encoding.UTF8.GetBytes(body),
            LastModifiedDateTime: new DateTimeOffset(2026, 5, 28, 0, 0, 0, TimeSpan.Zero));
}

public readonly record struct DocumentKey(string SiteId, string DriveId, string ItemId);

public sealed record SeededDocument(
    DocumentKey Key,
    string Name,
    string MimeType,
    byte[] Content,
    DateTimeOffset LastModifiedDateTime)
{
    public DriveItem ToDriveItem() => new()
    {
        Id = Key.ItemId,
        Name = Name,
        MimeType = MimeType,
        Size = Content.LongLength,
        WebUrl = $"https://contoso.sharepoint.com/sites/{Key.SiteId}/drives/{Key.DriveId}/items/{Key.ItemId}",
        LastModifiedDateTime = LastModifiedDateTime,
    };
}
