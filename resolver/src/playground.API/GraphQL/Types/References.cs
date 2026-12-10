using HotChocolate.ApolloFederation.Types;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

// Entities owned by other subgraphs. Only their key is known here, so these are stubs that the router
// uses to continue the query in the owning subgraph.

/// <summary>Order Subgraph Reference.</summary>
/// <param name="SalesChannelOrderId">The id of the order within its sales channel.</param>
/// <param name="SalesChannelCode">The code of the sales channel the order was placed through.</param>
[Key("salesChannelOrderId salesChannelCode", resolvable: false)]
public sealed record Order(string SalesChannelOrderId, string SalesChannelCode);

/// <summary>Customer Subgraph Reference.</summary>
[Key("id", resolvable: false)]
public sealed record Customer([property: ID] string Id);

/// <summary>MerchandiseProduct Subgraph Reference.</summary>
[Key("id", resolvable: false)]
public sealed record MerchandiseProduct([property: ID] string Id);

/// <summary>Store Subgraph Reference.</summary>
[Key("id", resolvable: false)]
public sealed record Store([property: ID] string Id);
