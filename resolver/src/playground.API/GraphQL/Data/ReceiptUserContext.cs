using System.Security.Claims;
using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Loyalty;

namespace playground.API.GraphQL.Data;

/// <summary>
/// The customer the receipts are being requested for. Repositories only see this type, so they don't depend on how
/// the user was identified (token, a test, ...).
/// </summary>
/// <param name="CcpId">The CCP id whose receipts may be returned. Receipts of other CCP ids are never returned.</param>
/// <param name="LoyaltyAssociationCode">
/// The loyalty association number supplied in the query input, only when the loyalty service confirmed it belongs to
/// <paramref name="CcpId"/>; null otherwise.
/// </param>
public sealed record ReceiptUserContext(string CcpId, string? LoyaltyAssociationCode = null)
{
    /// <summary>
    /// Creates the context, without a loyalty association number, for a caller who satisfies the
    /// <see cref="GraphQLPolicy"/>, which guarantees the CCP id claim.
    /// </summary>
    /// <exception cref="InvalidOperationException">The caller has no CCP id, i.e. the policy was not enforced.</exception>
    public static ReceiptUserContext For(ClaimsPrincipal user)
        => user.FindFirst(GraphQLPolicy.SubjectClaim)?.Value is { Length: > 0 } ccpId
            ? new ReceiptUserContext(ccpId)
            : throw new InvalidOperationException($"The caller has no '{GraphQLPolicy.SubjectClaim}' claim; the {GraphQLPolicy.Name} policy must be enforced first.");

    /// <summary>
    /// Creates the context like <see cref="For(ClaimsPrincipal)"/> and keeps the (trimmed) <paramref name="loyaltyAssociationCode"/>
    /// only if <paramref name="loyaltyValidator"/> confirms it belongs to the caller's CCP id. A blank code is treated
    /// as absent and is not validated.
    /// </summary>
    /// <exception cref="InvalidOperationException">The caller has no CCP id, i.e. the policy was not enforced.</exception>
    public static async ValueTask<ReceiptUserContext> ForAsync(
        ClaimsPrincipal user,
        string? loyaltyAssociationCode,
        ILoyaltyValidator loyaltyValidator,
        CancellationToken cancellationToken)
    {
        var context = For(user);

        if (string.IsNullOrWhiteSpace(loyaltyAssociationCode))
        {
            return context;
        }

        var code = loyaltyAssociationCode.Trim();
        return await loyaltyValidator.IsValidAsync(context.CcpId, code, cancellationToken)
            ? context with { LoyaltyAssociationCode = code }
            : context;
    }
}
