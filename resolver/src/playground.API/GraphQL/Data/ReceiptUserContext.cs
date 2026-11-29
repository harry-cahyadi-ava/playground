using playground.API.GraphQL.Authorization;

namespace playground.API.GraphQL.Data;

/// <summary>
/// The customer the receipts are being requested for. Repositories only see this type, so they don't depend on how
/// the user was identified (token, a test, ...).
/// </summary>
/// <param name="CcpId">The CCP id whose receipts may be returned. Receipts of other CCP ids are never returned.</param>
/// <param name="LoyaltyAssociationCode">The optional loyalty association code supplied in the query input.</param>
public sealed record ReceiptUserContext(string CcpId, string? LoyaltyAssociationCode = null)
{
    /// <summary>
    /// Creates the context for the caller of a successfully authorised request, or returns null when the request is
    /// anonymous, its token was rejected, or the token carries no CCP id. A blank
    /// <paramref name="loyaltyAssociationCode"/> is treated as absent.
    /// </summary>
    public static ReceiptUserContext? For(AuthorizationResult? authorization, string? loyaltyAssociationCode)
        => authorization is { Succeeded: true, User.CcpId: { Length: > 0 } ccpId }
            ? new ReceiptUserContext(ccpId, string.IsNullOrWhiteSpace(loyaltyAssociationCode) ? null : loyaltyAssociationCode.Trim())
            : null;
}
