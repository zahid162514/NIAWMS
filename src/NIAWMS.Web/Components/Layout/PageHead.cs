namespace NIAWMS.Web.Components.Layout;

// The caller owns the title and validation state; the shared head owns resource order.
public sealed record PageHead(string? Title, bool Authentication, bool HasValidationErrors);
