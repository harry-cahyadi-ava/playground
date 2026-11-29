using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>The input for the receipt query.</summary>
public sealed record ReceiptInput
{
    /// <summary>The transaction ID to find.</summary>
    [ID]
    public required string TransactionId { get; init; }

    /// <summary>Encoded value of the loyalty association number (e.g. flybuys).</summary>
    public string? LoyaltyAssociationCode { get; init; }
}

/// <summary>The input for the receipts query.</summary>
public sealed record ReceiptsInput
{
    public ReceiptFilterInput? Filter { get; init; }

    public ReceiptPaginationInput? Pagination { get; init; }

    /// <summary>Encoded value of the loyalty association number (e.g. flybuys).</summary>
    public string? LoyaltyAssociationCode { get; init; }
}

/// <summary>
/// Cursor-based pagination (Relay semantics).
/// Cursors are opaque: pass back values taken from an edge or from PageInfo, and do not parse or construct them.
/// Cursors are positional, so they are only stable while the underlying results do not change.
/// <para>
/// - Use `first` (optionally with `after`) to page forwards, or `last` (optionally with `before`) to page backwards.
/// - If neither `first` nor `last` is supplied, a page of 20 items is returned.
/// - `first` and `last` must be between 0 and 100, otherwise the request is rejected.
/// </para>
/// </summary>
public sealed record ReceiptPaginationInput
{
    /// <summary>The number of items to return, counting forwards from `after` (or from the start).</summary>
    public int? First { get; init; }

    /// <summary>Return the items that come after this cursor.</summary>
    public string? After { get; init; }

    /// <summary>The number of items to return, counting backwards from `before` (or from the end).</summary>
    public int? Last { get; init; }

    /// <summary>Return the items that come before this cursor.</summary>
    public string? Before { get; init; }
}

/// <summary>
/// The filter to apply when selecting receipts to return.
/// When multiple properties are set, selection is performed against the intersection of the inputs.
/// </summary>
public sealed record ReceiptFilterInput
{
    /// <summary>The ids of the orders that returned transactions must have.</summary>
    [ID]
    public IReadOnlyList<string>? OrderIds { get; init; }

    /// <summary>The id of the store that returned transactions must have.</summary>
    [ID]
    public string? StoreId { get; init; }

    /// <summary>The brand of the store that returned transactions must have.</summary>
    public ReceiptTransactionStoreBrand? StoreBrand { get; init; }

    /// <summary>The sales channel of the store that returned transactions must have.</summary>
    public ReceiptTransactionSalesChannel? SalesChannel { get; init; }

    /// <summary>The earliest date (inclusive) that returned transactions must have.</summary>
    public DateTimeOffset? DateFrom { get; init; }

    /// <summary>The latest date (inclusive) that returned transactions must have.</summary>
    public DateTimeOffset? DateTo { get; init; }
}
