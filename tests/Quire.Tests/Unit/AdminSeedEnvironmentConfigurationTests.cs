using Microsoft.Extensions.Configuration;
using Quire.Web.Configurations;

namespace Quire.Tests.Unit;

public class AdminSeedEnvironmentConfigurationTests
{
    [Fact]
    public void Dotenv_admin_values_are_mapped_to_seed_settings()
    {
        WithEnvFile("ADMIN_EMAIL=local@example.com\nADMIN_PASSWORD=\"a=value with spaces\"\n", (path, config) =>
        {
            AdminSeedEnvironmentConfiguration.AddTo(config, path);

            Assert.Equal("local@example.com", config["Seed:AdminEmail"]);
            Assert.Equal("a=value with spaces", config["Seed:AdminPassword"]);
        });
    }

    [Fact]
    public void Existing_seed_settings_are_not_overridden_by_dotenv()
    {
        WithEnvFile("ADMIN_EMAIL=dotenv@example.com\nADMIN_PASSWORD=dotenv-password\n", (path, config) =>
        {
            config["Seed:AdminEmail"] = "secrets@example.com";
            config["Seed:AdminPassword"] = "existing-secret";

            AdminSeedEnvironmentConfiguration.AddTo(config, path);

            Assert.Equal("secrets@example.com", config["Seed:AdminEmail"]);
            Assert.Equal("existing-secret", config["Seed:AdminPassword"]);
        });
    }

    [Fact]
    public void Process_environment_values_take_precedence_over_dotenv()
    {
        WithEnvFile("ADMIN_EMAIL=dotenv@example.com\nADMIN_PASSWORD=dotenv-password\n", (path, config) =>
        {
            config["ADMIN_EMAIL"] = "environment@example.com";
            config["ADMIN_PASSWORD"] = "environment-password";

            AdminSeedEnvironmentConfiguration.AddTo(config, path);

            Assert.Equal("environment@example.com", config["Seed:AdminEmail"]);
            Assert.Equal("environment-password", config["Seed:AdminPassword"]);
        });
    }

    private static void WithEnvFile(string content, Action<string, IConfigurationManager> test)
    {
        var path = Path.Combine(Path.GetTempPath(), "quire-env-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);

        try
        {
            File.WriteAllText(Path.Combine(path, ".env"), content);
            test(path, new ConfigurationManager());
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
