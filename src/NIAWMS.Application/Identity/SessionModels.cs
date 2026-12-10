namespace NIAWMS.Application.Identity;

public sealed record SessionState(bool MustChangePassword, bool NeedsMfaEnrollment, bool NeedsMfaChallenge, string UserName);
public sealed record SignInOutcome(bool Succeeded, bool RequiresTwoFactor);
public sealed record MfaSetup(string Secret, string Uri);

