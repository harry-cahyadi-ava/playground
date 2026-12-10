using HotChocolate.AspNetCore.Extensions;
using playground.API.GraphQL.Authorization;

namespace playground.API.GraphQL.Configuration;

public static class EndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the GraphQL endpoint (default route: <c>/graphql</c>), authenticated with the subgraph's own
    /// <see cref="GraphQLPolicy.AuthenticationScheme"/>. Requires <c>UseAuthorization()</c>, which applies the
    /// endpoint's <see cref="GraphQLPolicy.Endpoint"/> policy.
    /// </summary>
    public static GraphQLEndpointConventionBuilder MapGraphQLEndpoint(this IEndpointRouteBuilder endpoints, string path = "/graphql")
        => endpoints.MapGraphQL(path).RequireAuthorization(GraphQLPolicy.Endpoint);
}
