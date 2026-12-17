using System.ComponentModel.DataAnnotations;

namespace Quire.Web.Configurations.Options;

public class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>
    /// Redirect to HTTPS and mark cookies as Secure. Keep this on everywhere except the local
    /// Docker Compose demo, which is served over plain http://localhost.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>Login and registration attempts allowed per IP address per minute.</summary>
    [Range(1, 10_000)]
    public int AuthAttemptsPerMinute { get; set; } = 10;

    /// <summary>
    /// Folder for the keys that encrypt login cookies. Set it in containers; otherwise every
    /// restart creates new keys and signs everybody out.
    /// </summary>
    public string? DataProtectionKeysPath { get; set; }
}
