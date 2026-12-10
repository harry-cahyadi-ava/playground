namespace playground.API.GraphQL.Authorization;

/// <summary>
/// Configures the subgraph's JWT bearer scheme (<see cref="GraphQLPolicy.AuthenticationScheme"/>) and the
/// <see cref="GraphQLPolicy"/>.
/// </summary>
public sealed class AuthorizationOptions
{
    public const string SectionName = "GraphQL:Authorization";

    /// <summary>
    /// The OpenID Connect authority that issues the tokens, e.g. <c>https://login.example.com</c>.
    /// Its discovery document supplies the signing keys and the issuer.
    /// </summary>
    public string Authority { get; set; } = string.Empty;

    /// <summary>
    /// An issuer (<c>iss</c> claim) to accept in addition to the one in the authority's discovery document, compared
    /// exactly. Leave empty to accept only the discovered issuer.
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>The audience (<c>aud</c> claim) that tokens must be issued for.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Whether the discovery document must be fetched over HTTPS. Only turn this off for local development.</summary>
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>The claim that holds the caller's roles.</summary>
    public string RoleClaimType { get; set; } = "roles";

    /// <summary>Roles the caller must hold to satisfy the <see cref="GraphQLPolicy"/>. All of them are required.</summary>
    public string[] RequiredRoles { get; set; } = [];
}
