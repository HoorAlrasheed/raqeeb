namespace Raqeeb.Api.Options;

/// <summary>What to create on startup. Values come from User Secrets in development.</summary>
public class SeedOptions
{
    public const string SectionName = "Seed";

    public string? AdminEmail { get; set; }

    public string? AdminPassword { get; set; }

    /// <summary>Creates one demo account per role, all with <see cref="DemoPassword"/>.</summary>
    public bool DemoUsers { get; set; }

    public string? DemoPassword { get; set; }
}
