namespace Customers.Api.Infrastructure.Security;

public static class CommonPasswords
{
    private const string ResourceName = "Customers.Api.Infrastructure.Security.common-passwords.txt";

    private static readonly Lazy<HashSet<string>> Set = new(Load);

    public static bool Contains(string password) => Set.Value.Contains(password);

    private static HashSet<string> Load()
    {
        using var stream = typeof(CommonPasswords).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' is missing.");
        using var reader = new StreamReader(stream);
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } line)
            if (line.Length > 0) set.Add(line);
        return set;
    }
}
