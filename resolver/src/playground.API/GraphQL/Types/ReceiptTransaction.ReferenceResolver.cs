using System.Security.Claims;
using HotChocolate;
using HotChocolate.ApolloFederation.Resolvers;
using Microsoft.AspNetCore.Authorization;
using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Data;
using playground.API.GraphQL.DataLoaders;

namespace playground.API.GraphQL.Types;

public sealed partial record ReceiptTransaction
{
    /// <summary>
    /// Resolves a <see cref="ReceiptTransaction"/> that another subgraph references by id (through <c>_entities</c>).
    /// </summary>
    /// <remarks>
    /// <c>_entities</c> is a federation field that stays open, and a reference resolver cannot carry <c>[Authorize]</c>,
    /// so the <see cref="GraphQLPolicy"/> is checked here: the caller must be a signed-in customer, and only their own
    /// receipts are returned. A missing receipt and one owned by someone else are both a plain null, like the
    /// <c>receipt</c> query: a reference this subgraph cannot resolve is normal in federation, not an error. Lookups use
    /// the DataLoader, so many references in one request become a single batched repository call.
    /// </remarks>
    [ReferenceResolver]
    public static async Task<ReceiptTransaction?> ResolveReferenceAsync(
        string id,
        ClaimsPrincipal claimsPrincipal,
        [Service] IAuthorizationService authorizationService,
        IReceiptByIdDataLoader receiptById,
        CancellationToken cancellationToken)
    {
        if (!(await authorizationService.AuthorizeAsync(claimsPrincipal, GraphQLPolicy.Name)).Succeeded)
        {
            // The same codes [Authorize] uses, so AuthErrorFilter explains an unauthenticated caller in the same way.
            throw new GraphQLException(
                ErrorBuilder.New()
                    .SetMessage(NotAuthorizedMessage)
                    .SetCode(claimsPrincipal.Identity?.IsAuthenticated == true
                        ? ErrorCodes.Authentication.NotAuthorized
                        : ErrorCodes.Authentication.NotAuthenticated)
                    .Build());
        }

        var user = ReceiptUserContext.For(claimsPrincipal);
        return await receiptById.LoadAsync(new ReceiptByIdKey(user, id), cancellationToken);
    }

    // HotChocolate's message for a caller that [Authorize] rejects.
    private const string NotAuthorizedMessage = "The current user is not authorized to access this resource.";
}
