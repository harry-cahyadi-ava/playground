using playground.API.GraphQL.Paging;

namespace playground.API.GraphQL.Types;

/// <summary>A page of transactions.</summary>
/// <param name="Edges">The transactions in the requested page, each with its own cursor.</param>
/// <param name="PageInfo">The details about the page of transactions returned.</param>
public sealed record ReceiptTransactionConnection(IReadOnlyList<ReceiptTransactionEdge> Edges, PageInfo PageInfo)
    : IReceiptsResponse
{
    public static ReceiptTransactionConnection From(Page<ReceiptTransaction> page)
        => new(page.ToEdges(static (cursor, node) => new ReceiptTransactionEdge(cursor, node)), page.PageInfo);
}

/// <summary>A transaction together with the cursor that identifies its position in the connection.</summary>
/// <param name="Cursor">The cursor of this transaction, for use as <c>after</c> or <c>before</c>.</param>
/// <param name="Node">The transaction node.</param>
public sealed record ReceiptTransactionEdge(string Cursor, ReceiptTransaction Node);

/// <summary>A page of the items of a transaction, in the order they appear on the transaction.</summary>
/// <param name="Edges">The transaction items in the requested page, each with its own cursor.</param>
/// <param name="PageInfo">The details about the page of items returned.</param>
public sealed record ReceiptTransactionItemConnection(IReadOnlyList<ReceiptTransactionItemEdge> Edges, PageInfo PageInfo)
{
    public static ReceiptTransactionItemConnection From(Page<ReceiptTransactionItem> page)
        => new(page.ToEdges(static (cursor, node) => new ReceiptTransactionItemEdge(cursor, node)), page.PageInfo);
}

/// <summary>A transaction item together with the cursor that identifies its position in the connection.</summary>
/// <param name="Cursor">The cursor of this item, for use as <c>after</c> or <c>before</c>.</param>
/// <param name="Node">The transaction item node.</param>
public sealed record ReceiptTransactionItemEdge(string Cursor, ReceiptTransactionItem Node);
