using System.Security.Claims;

namespace playground.Api.Tests.GraphQL;

/// <summary>Callers as JwtBearer would authenticate them: claim names as issued (<c>sub</c>, <c>roles</c>).</summary>
internal static class TestUsers
{
    /// <summary>No token was sent, or it was rejected.</summary>
    public static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    /// <summary>A signed-in caller with the given CCP id (none when null) and roles.</summary>
    public static ClaimsPrincipal Customer(string? ccpId = TestReceipts.CcpId, params string[] roles)
    {
        var claims = roles.Select(role => new Claim("roles", role)).ToList();

        if (ccpId is not null)
        {
            claims.Add(new Claim(GraphQLPolicy.SubjectClaim, ccpId));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, GraphQLPolicy.AuthenticationScheme, GraphQLPolicy.SubjectClaim, "roles"));
    }
}
