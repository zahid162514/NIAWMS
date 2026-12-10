namespace NIAWMS.Web.Components.Layout;

// Plain text only: Razor encodes the values; actions remain in the parent view.
public sealed record PageHeadingText(string Eyebrow, string Title, string Description);
