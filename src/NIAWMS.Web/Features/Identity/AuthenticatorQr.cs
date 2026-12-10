using System.Text;
using QRCoder;

namespace NIAWMS.Web.Features.Identity;

// Encode locally into a numeric SVG path. No data URL, extra HTTP route, CSP change or external service.
public sealed record AuthenticatorQr(int Size, string Path)
{
    public static AuthenticatorQr? Create(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || Encoding.UTF8.GetByteCount(uri) > 1024 || !uri.StartsWith("otpauth://totp/", StringComparison.Ordinal)) return null;
        using var data = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        var matrix = data.ModuleMatrix; // Includes the quiet zone.
        var path = new StringBuilder();
        for (var y = 0; y < matrix.Count; y++)
        for (var x = 0; x < matrix[y].Count; x++)
            if (matrix[y][x]) path.Append(FormattableString.Invariant($"M{x} {y}h1v1h-1z"));
        return new(matrix.Count, path.ToString());
    }
}
