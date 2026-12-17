namespace Quire.Web.Configurations.Options;

public class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Convenient on a developer PC and in Docker Compose. In production this stays off:
    /// the migration script is reviewed, approved and run by the deployment pipeline.
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}

public class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Adds sample categories and products when the catalogue is empty.</summary>
    public bool SampleCatalog { get; set; }

    /// <summary>The first admin account. Supply through user secrets or environment variables only.</summary>
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }
}
