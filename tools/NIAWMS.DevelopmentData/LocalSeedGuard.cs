namespace NIAWMS.DevelopmentData;

internal static class LocalSeedGuard
{
    internal static void RequireTarget(string server, string database)
    {
        var local = new[] { @".\SQLEXPRESS", @"localhost\SQLEXPRESS", Environment.MachineName + @"\SQLEXPRESS" };
        if (!local.Contains(server, StringComparer.OrdinalIgnoreCase) || database != "Niawms_Development")
            throw new InvalidOperationException("Synthetic data is allowed only in Niawms_Development on this PC's SQL Express instance.");
    }
}
