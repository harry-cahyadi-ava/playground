namespace playground.API.GraphQL.Loyalty;

/// <summary>Configures the loyalty service that confirms a loyalty association number belongs to the caller.</summary>
public sealed class LoyaltyOptions
{
    public const string SectionName = "GraphQL:LoyaltyService";

    /// <summary>The absolute base URL of the loyalty service, e.g. <c>https://loyalty.example.com/api/</c>.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>The path of the validation endpoint, relative to <see cref="BaseUrl"/>, e.g. <c>validate</c>.</summary>
    public string ValidationUrlPath { get; set; } = string.Empty;

    /// <summary>
    /// How long each validation request to the loyalty service may take before the number is treated as not validated.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
