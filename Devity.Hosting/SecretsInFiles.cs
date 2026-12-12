using Microsoft.Extensions.Configuration;

namespace Devity.Hosting;

/// <summary>Finds configuration values that look like secrets and whose effective value comes from a file
/// (appsettings*.json), which lives in the repository.</summary>
public static class SecretsInFiles
{
    private static readonly string[] SecretSuffixes = ["password", "apikey", "secret", "clientsecret", "token"];

    public static IEnumerable<string> Find(IConfigurationRoot configuration)
    {
        var providers = configuration.Providers.ToList();
        foreach (var (key, value) in configuration.AsEnumerable())
        {
            if (string.IsNullOrEmpty(value) || !LooksSecret(key, value))
            {
                continue;
            }

            // The last provider that has the key is the one whose value wins.
            for (var i = providers.Count - 1; i >= 0; i--)
            {
                if (providers[i].TryGet(key, out var provided) && provided is not null)
                {
                    if (providers[i] is FileConfigurationProvider)
                    {
                        yield return key;
                    }

                    break;
                }
            }
        }
    }

    internal static bool LooksSecret(string key, string value)
    {
        var name = key[(key.LastIndexOf(':') + 1)..].Replace("_", string.Empty).ToLowerInvariant();
        if (key.StartsWith("ConnectionStrings:", StringComparison.OrdinalIgnoreCase))
        {
            return value.Contains("password=", StringComparison.OrdinalIgnoreCase)
                || value.Contains("pwd=", StringComparison.OrdinalIgnoreCase);
        }

        return SecretSuffixes.Any(name.EndsWith);
    }
}
