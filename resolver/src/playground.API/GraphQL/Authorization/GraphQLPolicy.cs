using Microsoft.AspNetCore.Authorization;

namespace playground.API.GraphQL.Authorization;

/// <summary>
/// The authentication scheme and authorisation policies of the GraphQL endpoint. They are separate from anything the
/// host application registers, so the subgraph can run next to REST APIs that use their own <c>Bearer</c> scheme,
/// default scheme, claim mapping or fallback policy without affecting them.
/// </summary>
public static class GraphQLPolicy
{
    /// <summary>
    /// The policy for receipt data. Applied with <c>[Authorize(Policy = GraphQLPolicy.Name)]</c> to the root queries,
    /// and checked imperatively when receipts are resolved as entities (<c>_entities</c>).
    /// </summary>
    public const string Name = "GraphQL";

    /// <summary>
    /// The JWT bearer scheme that authenticates GraphQL callers. Callers still send <c>Authorization: Bearer ...</c>;
    /// the name only keeps the scheme apart from the host's own <c>Bearer</c> scheme.
    /// </summary>
    public const string AuthenticationScheme = "GraphQLBearer";

    /// <summary>The claim that holds the caller's CCP id. Receipts are only ever returned for this CCP id.</summary>
    public const string SubjectClaim = "sub";

    /// <summary>
    /// The policy of the <c>/graphql</c> endpoint itself (see <see cref="Configuration.EndpointRouteBuilderExtensions.MapGraphQLEndpoint"/>).
    /// It makes ASP.NET Core authenticate the request with <see cref="AuthenticationScheme"/> only, and never rejects:
    /// a missing or rejected token leaves the caller anonymous, and <c>[Authorize]</c> on the fields decides. Because
    /// the endpoint has its own policy, a fallback policy of the host does not apply to it.
    /// </summary>
    public static AuthorizationPolicy Endpoint { get; } = new AuthorizationPolicyBuilder(AuthenticationScheme)
        .RequireAssertion(static _ => true)
        .Build();

    /// <summary>
    /// Requires a caller authenticated by <see cref="AuthenticationScheme"/>, with a CCP id, who holds every one of
    /// <paramref name="requiredRoles"/>.
    /// </summary>
    public static void Configure(AuthorizationPolicyBuilder policy, IEnumerable<string> requiredRoles)
    {
        policy.AddAuthenticationSchemes(AuthenticationScheme).RequireAuthenticatedUser().RequireClaim(SubjectClaim);

        // RequireRole accepts any of the roles it is given, so each role is a separate requirement to need all of them.
        foreach (var role in requiredRoles)
        {
            policy.RequireRole(role);
        }
    }
}
