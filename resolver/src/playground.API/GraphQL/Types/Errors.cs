using playground.API.GraphQL.Authorization;
using HotChocolate.ApolloFederation.Types;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

[InterfaceType]
public interface IError
{
    string Message { get; }
}

// Other subgraphs return the same error types in their response unions,
// so they are @shareable to keep supergraph composition valid.

[Shareable]
public sealed record NotFoundError(string Message) : IError, IReceiptResponse
{
    /// <summary>The error for a receipt that does not exist or does not belong to the signed-in customer.</summary>
    public static NotFoundError ForReceipt(string transactionId) => new($"Receipt '{transactionId}' was not found.");
}

[Shareable]
public sealed record UnauthorizedError(string Message) : IError, IReceiptResponse, IReceiptsResponse
{
    public static readonly UnauthorizedError SignInRequired = new("A signed-in customer is required to view receipts.");

    /// <summary>
    /// The error for a caller that may not view receipts: the reason the token was rejected (invalid, expired, missing
    /// a required role, ...), or <see cref="SignInRequired"/> when no token was sent or it identifies no customer.
    /// </summary>
    public static UnauthorizedError For(AuthorizationResult? authorization)
        => authorization is { Succeeded: false, Message: { Length: > 0 } message } ? new(message) : SignInRequired;
}

[Shareable]
public sealed record InternalServerError(string Message) : IError, IReceiptResponse, IReceiptsResponse
{
    public static readonly InternalServerError Unexpected = new("An unexpected error occurred while retrieving receipts.");

    /// <summary>
    /// <see cref="Unexpected"/>, plus a reference the client can quote to find the matching server logs (the request's
    /// trace id). Without a reference it is the plain <see cref="Unexpected"/> error.
    /// </summary>
    public static InternalServerError WithReference(string? reference)
        => reference is null ? Unexpected : new($"{Unexpected.Message} Reference: {reference}.");
}
