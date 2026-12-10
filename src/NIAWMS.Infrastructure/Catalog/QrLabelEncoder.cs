using NIAWMS.Application.Catalog;
using QRCoder;
namespace NIAWMS.Infrastructure.Catalog;
public sealed class QrLabelEncoder : IAssetLabelEncoder
{
    public byte[] EncodePng(string url)
    {
        using var data=QRCodeGenerator.GenerateQrCode(url,QRCodeGenerator.ECCLevel.Q);
        using var image=new PngByteQRCode(data);
        return image.GetGraphic(8);
    }
}
