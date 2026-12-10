namespace playground.API.GraphQL.Loyalty;

/// <summary>
/// Temporary <see cref="ILoyaltyValidator"/> that accepts every loyalty association number without calling the loyalty
/// service, until that service is available. It does not check that the number belongs to the caller.
/// </summary>
internal sealed class AlwaysValidLoyaltyValidator : ILoyaltyValidator
{
    public Task<bool> IsValidAsync(string ccpId, string loyaltyAssociationCode, CancellationToken cancellationToken)
        => Task.FromResult(true);
}
