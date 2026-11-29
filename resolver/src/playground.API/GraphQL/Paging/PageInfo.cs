using HotChocolate.ApolloFederation.Types;

namespace playground.API.GraphQL.Paging;

/// <summary>The details about a page of items.</summary>
[Shareable]
public sealed record PageInfo(
    bool HasNextPage,
    bool HasPreviousPage,
    string? StartCursor,
    string? EndCursor,
    int? TotalCount);
