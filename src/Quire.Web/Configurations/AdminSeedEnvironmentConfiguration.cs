using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Quire.Web.Configurations;

public static class AdminSeedEnvironmentConfiguration
{
    private static readonly HashSet<string> AdminVariables =
        new(StringComparer.OrdinalIgnoreCase) { "ADMIN_EMAIL", "ADMIN_PASSWORD" };

    public static void AddTo(IConfigurationManager configuration, string contentRootPath)
    {
        var envFile = FindEnvFile(contentRootPath);
        var envFileValues = envFile is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : ReadEnvFile(envFile);
        var seedSettings = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        AddIfMissing(configuration, seedSettings, envFileValues, "Seed:AdminEmail", "ADMIN_EMAIL");
        AddIfMissing(configuration, seedSettings, envFileValues, "Seed:AdminPassword", "ADMIN_PASSWORD");

        if (seedSettings.Count > 0)
        {
            configuration.AddInMemoryCollection(seedSettings);
        }
    }

    private static void AddIfMissing(
        IConfiguration configuration,
        IDictionary<string, string?> seedSettings,
        IReadOnlyDictionary<string, string> envFileValues,
        string seedKey,
        string environmentKey)
    {
        if (!string.IsNullOrWhiteSpace(configuration[seedKey]))
        {
            return;
        }

        var value = configuration[environmentKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            envFileValues.TryGetValue(environmentKey, out value);
        }

        if (!string.IsNullOrWhiteSpace(value))
        {
            seedSettings[seedKey] = value;
        }
    }

    private static string? FindEnvFile(string contentRootPath)
    {
        for (var directory = new DirectoryInfo(contentRootPath); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            if (File.Exists(Path.Combine(directory.FullName, "Quire.slnx"))
                || Directory.Exists(Path.Combine(directory.FullName, ".git")))
            {
                break;
            }
        }

        return null;
    }

    private static Dictionary<string, string> ReadEnvFile(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lineNumber = 0;

        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;
            var entry = line.Trim();
            if (entry.Length == 0 || entry.StartsWith('#'))
            {
                continue;
            }

            var separator = entry.IndexOf('=');
            if (separator <= 0)
            {
                throw new InvalidOperationException($"Invalid .env entry on line {lineNumber}.");
            }

            var key = entry[..separator].Trim();
            if (!AdminVariables.Contains(key))
            {
                continue;
            }

            values[key] = ParseValue(entry[(separator + 1)..].Trim(), key, lineNumber);
        }

        return values;
    }

    private static string ParseValue(string value, string key, int lineNumber)
    {
        if (value.Length == 0)
        {
            return value;
        }

        if (value[0] == '"')
        {
            try
            {
                return JsonSerializer.Deserialize<string>(value)
                    ?? throw new InvalidOperationException($"Invalid quoted {key} in .env on line {lineNumber}.");
            }
            catch (JsonException)
            {
                throw new InvalidOperationException($"Invalid quoted {key} in .env on line {lineNumber}.");
            }
        }

        if (value[0] == '\'')
        {
            if (value.Length < 2 || value[^1] != '\'')
            {
                throw new InvalidOperationException($"Invalid quoted {key} in .env on line {lineNumber}.");
            }

            return value[1..^1];
        }

        return value;
    }
}
