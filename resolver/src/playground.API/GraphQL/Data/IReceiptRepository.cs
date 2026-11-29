using playground.API.GraphQL.Paging;
using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.Data;

/// <summary>Data access contract for receipts (e.g. implemented by a client for the Digital Receipt Service).</summary>
public interface IReceiptRepository
{
    /// <summary>
    /// Loads the user's receipts by transaction id. Ids without a receipt, or whose receipt belongs to another
    /// customer (or to no customer), are absent from the returned dictionary.
    /// </summary>
    ValueTask<IReadOnlyDictionary<string, ReceiptTransaction>> GetByIdsAsync(
        ReceiptUserContext user,
        IReadOnlyList<string> transactionIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Loads one page of the user's receipts, narrowed by the optional <paramref name="filter"/>, in the order the
    /// data source returns them. A customer without matching receipts gets an empty page.
    /// </summary>
    ValueTask<Page<ReceiptTransaction>> GetPageAsync(
        ReceiptUserContext user,
        ReceiptFilterInput? filter,
        PageRequest page,
        CancellationToken cancellationToken);
}
