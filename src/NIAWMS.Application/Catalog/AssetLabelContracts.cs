using NIAWMS.Domain.Catalog;

namespace NIAWMS.Application.Catalog;

public interface IAssetLabelEncoder { byte[] EncodePng(string url); }
public sealed class AssetLinkOptions
{
    public Uri BaseUri { get; }
    public AssetLinkOptions(string baseUrl)
    {
        if(!Uri.TryCreate(baseUrl,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || uri.AbsolutePath!="/") throw new ArgumentException("App:PublicBaseUrl must be a canonical HTTPS origin without credentials, path, query or fragment.");
        BaseUri=uri;
    }
    public string ForAsset(Guid id) => new Uri(BaseUri,$"assets/{id:D}").AbsoluteUri;
}
