namespace playground.API.GraphQL.Loyalty;

/// <summary>Checks that a loyalty association number (e.g. Flybuys) belongs to a customer.</summary>
public interface ILoyaltyValidator
{
    /// <summary>
    /// Returns true only when the loyalty service confirms that <paramref name="loyaltyAssociationCode"/> belongs to
    /// <paramref name="ccpId"/>. Returns false when it does not, or when the service cannot be reached or answers
    /// unexpectedly.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    Task<bool> IsValidAsync(string ccpId, string loyaltyAssociationCode, CancellationToken cancellationToken);
}
