using System.Globalization;
namespace NIAWMS.Application.Identity;

public sealed record SessionSnapshot(bool IsActive, string? SecurityStamp, int AuthorizationVersion, bool MfaEnabled);
public static class SessionPolicy
{
    public static bool IsCurrent(SessionSnapshot? current, string? stamp, string? version,
        string? issuedText, bool mfaClaim, DateTimeOffset now)
    {
        if (current is not { IsActive:true } || string.IsNullOrEmpty(stamp) || stamp != current.SecurityStamp
            || version != current.AuthorizationVersion.ToString(CultureInfo.InvariantCulture)
            || !long.TryParse(issuedText,NumberStyles.Integer,CultureInfo.InvariantCulture,out var issued)) return false;
        var age=now.ToUnixTimeSeconds()-issued;
        return age >= 0 && age <= 8*60*60 && (!mfaClaim || current.MfaEnabled);
    }
}
