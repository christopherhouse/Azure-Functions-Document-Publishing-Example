namespace DocumentPublishing.Shared.Sitecore;

public interface ISitecoreClient
{
    Task UploadAsync(SitecoreUploadRequest request, CancellationToken ct);
}
