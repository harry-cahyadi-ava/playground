using System.Collections.Frozen;
using playground.API.GraphQL.Paging;
using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.Data;

/// <summary>
/// Read-only, in-memory <see cref="IReceiptRepository"/> that stands in for the Digital Receipt Service until a real
/// data source is connected. Receipts are indexed once at construction, so lookups are dictionary hits and the
/// instance can be shared as a singleton across concurrent requests without locking. Receipts are returned in the
/// order they were supplied, which keeps positional cursors stable.
/// </summary>
public sealed class InMemoryReceiptRepository : IReceiptRepository
{
    private readonly FrozenDictionary<string, StoredReceipt> _byId;
    private readonly FrozenDictionary<string, StoredReceipt[]> _byCcpId;

    public InMemoryReceiptRepository(IEnumerable<StoredReceipt> receipts)
    {
        var all = receipts.ToArray();

        _byId = all.ToFrozenDictionary(r => r.Transaction.Id, StringComparer.Ordinal);

        // Receipts without a customer (anonymous purchases) are never returned to anyone.
        _byCcpId = all
            .Where(r => r.CcpId is not null)
            .GroupBy(r => r.CcpId!, StringComparer.Ordinal)
            .ToFrozenDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
    }

    public ValueTask<IReadOnlyDictionary<string, ReceiptTransaction>> GetByIdsAsync(
        ReceiptUserContext user,
        IReadOnlyList<string> transactionIds,
        CancellationToken cancellationToken)
    {
        // A remote implementation should fetch all ids in one call and map only what comes back.
        var result = new Dictionary<string, ReceiptTransaction>(transactionIds.Count, StringComparer.Ordinal);

        foreach (var id in transactionIds)
        {
            if (_byId.TryGetValue(id, out var receipt) && receipt.CcpId == user.CcpId)
            {
                result[id] = receipt.Transaction;
            }
        }

        return ValueTask.FromResult<IReadOnlyDictionary<string, ReceiptTransaction>>(result);
    }

    public ValueTask<Page<ReceiptTransaction>> GetPageAsync(
        ReceiptUserContext user,
        ReceiptFilterInput? filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        // An empty order id list means "no order matches", which is different from not filtering by order.
        if (!_byCcpId.TryGetValue(user.CcpId, out var candidates) || filter?.OrderIds is { Count: 0 })
        {
            return ValueTask.FromResult(Page<ReceiptTransaction>.Empty);
        }

        if (filter is not null)
        {
            var orderIds = filter.OrderIds?.ToHashSet(StringComparer.Ordinal);
            // Converted once per query, as a real query would send the stored code to the data source.
            var storeBrand = filter.StoreBrand is { } brand ? EnumDataValueConverter.ToDataValue(brand) : null;
            candidates = Array.FindAll(candidates, receipt => Matches(receipt, filter, orderIds, storeBrand));
        }

        // A remote implementation should filter and page at the source, and only map the returned page.
        return ValueTask.FromResult(Paginator.Slice(candidates, page).Map(static r => r.Transaction));
    }

    // Every property that is set must match (intersection); unset properties are ignored.
    private static bool Matches(StoredReceipt receipt, ReceiptFilterInput filter, HashSet<string>? orderIds, string? storeBrand)
    {
        var transaction = receipt.Transaction;

        return (orderIds is null || (transaction.Order is { } order && orderIds.Contains(order.SalesChannelOrderId)))
            && (filter.StoreId is null || transaction.FulfilmentStore.Id == filter.StoreId)
            && (storeBrand is null || string.Equals(receipt.StoreBrand, storeBrand, StringComparison.OrdinalIgnoreCase))
            && (filter.SalesChannel is null || transaction.SalesChannel == filter.SalesChannel)
            && (filter.DateFrom is null || transaction.ProcessedAt >= filter.DateFrom)
            && (filter.DateTo is null || transaction.ProcessedAt <= filter.DateTo);
    }
}
