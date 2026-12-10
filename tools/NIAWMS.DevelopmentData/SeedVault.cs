using System.Security.Cryptography;
using System.Text.Json;

namespace NIAWMS.DevelopmentData;

internal sealed class SeedVault
{
    internal static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niawms", "development-data");
    private static string FilePath => Path.Combine(DirectoryPath, "accounts.dpapi");
    public Guid DatasetId { get; set; } = Guid.NewGuid();
    public DateTimeOffset StartedUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool Complete { get; set; }
    public Dictionary<string, DemoAccount> Accounts { get; set; } = [];
    public Dictionary<string, Guid> Steps { get; set; } = [];

    internal static FileStream AcquireLock()
    {
        Directory.CreateDirectory(DirectoryPath);
        return new FileStream(Path.Combine(DirectoryPath, "seed.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    internal static SeedVault LoadOrCreate(bool create)
    {
        if (File.Exists(FilePath))
            return JsonSerializer.Deserialize<SeedVault>(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser))
                ?? throw new InvalidOperationException("Invalid protected development account store.");
        if (!create) throw new InvalidOperationException("No local synthetic dataset has been created.");
        var vault = new SeedVault();
        vault.Save();
        return vault;
    }

    internal void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var encrypted = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(this), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FilePath + ".pending", encrypted);
        File.Move(FilePath + ".pending", FilePath, true);
    }

    internal DemoAccount Account(string name)
    {
        if (!Accounts.TryGetValue(name, out var account))
        {
            account = new DemoAccount { UserName = name, Password = RandomPassword(), InitialPassword = RandomPassword() };
            Accounts.Add(name, account);
            Save();
        }
        return account;
    }

    private static string RandomPassword() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(36));

    internal static void ShowAccount(string name)
    {
        if (Console.IsOutputRedirected) throw new InvalidOperationException("Open a private interactive terminal; credentials must never be redirected to a file or log.");
        var vault = LoadOrCreate(false);
        if (!vault.Accounts.TryGetValue(name, out var account)) throw new InvalidOperationException("Unknown development account.");
        Console.WriteLine("LOCAL SYNTHETIC DATA ONLY — never use these accounts for a real pilot.");
        Console.WriteLine($"Username: {account.UserName}\nPassword: {account.Password}\nCurrent authenticator code: {Totp(account.AuthenticatorKey)}\nAuthenticator setup key: {account.AuthenticatorKey}");
    }

    internal static string Totp(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var decoded = new List<byte>();
        var bits = 0; var buffer = 0;
        foreach (var c in key.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c); bits += 5;
            if (bits >= 8) { bits -= 8; decoded.Add((byte)(buffer >> bits)); }
        }
        var counter = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        var hash = HMACSHA1.HashData(decoded.ToArray(), counter); var offset = hash[^1] & 15;
        var number = ((hash[offset] & 127) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1000000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}

internal sealed class DemoAccount
{
    public string UserName { get; set; } = "";
    public string InitialPassword { get; set; } = "";
    public string Password { get; set; } = "";
    public string AuthenticatorKey { get; set; } = "";
    public Guid UserId { get; set; }
    public bool Prepared { get; set; }
}
