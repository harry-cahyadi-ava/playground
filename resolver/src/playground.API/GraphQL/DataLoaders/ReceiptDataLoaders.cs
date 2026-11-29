using playground.API.GraphQL.Data;
using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.DataLoaders;

/// <summary>Identifies one receipt lookup: the transaction, and the user it must be returned to.</summary>
public readonly record struct ReceiptByIdKey(ReceiptUserContext User, string TransactionId);

/// <summary>Source generated DataLoaders. The generator emits <c>IReceiptByIdDataLoader</c> and its implementation.</summary>
public static class ReceiptDataLoaders
{
    /// <summary>
    /// Batches all receipt lookups made during one request (e.g. aliased <c>receipt</c> fields) into as few
    /// repository calls as possible. The user is part of the key, so a receipt is only returned to its owner.
    /// </summary>
    [DataLoader]
    public static async Task<IReadOnlyDictionary<ReceiptByIdKey, ReceiptTransaction>> GetReceiptByIdAsync(
        IReadOnlyList<ReceiptByIdKey> keys,
        IReceiptRepository repository,
        CancellationToken cancellationToken)
    {
        var results = new Dictionary<ReceiptByIdKey, ReceiptTransaction>(keys.Count);

        // A request carries a single customer, so this is normally one repository call
        // (one per distinct loyalty association code otherwise).
        foreach (var userKeys in keys.GroupBy(key => key.User))
        {
            var transactionIds = userKeys.Select(key => key.TransactionId).ToArray();
            var receipts = await repository.GetByIdsAsync(userKeys.Key, transactionIds, cancellationToken);

            foreach (var (transactionId, receipt) in receipts)
            {
                results[new ReceiptByIdKey(userKeys.Key, transactionId)] = receipt;
            }
        }

        return results;
    }
}
