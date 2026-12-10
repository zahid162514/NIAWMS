namespace NIAWMS.Web.Components.Feedback;

// The caller retains route values and authorization-sensitive actions.
public sealed record EmptyMessage(string Title, string Description, string Kind);
