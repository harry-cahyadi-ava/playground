using playground.API.GraphQL.Paging;
using HotChocolate;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>Resolvers for the <see cref="ReceiptTransaction"/> fields that are not plain properties.</summary>
[ObjectType<ReceiptTransaction>]
public static partial class ReceiptTransactionNode
{
    /// <summary>The items within the transaction, in the order they appear on the transaction.</summary>
    public static ReceiptTransactionItemConnection GetItems(
        [Parent] ReceiptTransaction transaction,
        ReceiptPaginationInput? pagination,
        [Service] PaginationOptions options)
        => ReceiptTransactionItemConnection.From(Paginator.Slice(transaction.Items, PageRequest.From(pagination, options)));
}
