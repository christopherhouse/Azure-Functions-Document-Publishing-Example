namespace DocumentPublishing.Shared.SharePoint;

public interface ISharePointClient
{
    Task<DriveItem> GetDriveItemAsync(string siteId, string driveId, string itemId, CancellationToken ct);
    Task<Stream> DownloadContentAsync(string siteId, string driveId, string itemId, CancellationToken ct);
}
