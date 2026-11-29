using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>The result of the <c>receipt</c> query: the transaction, or one of the errors.</summary>
[UnionType]
public interface IReceiptResponse;

/// <summary>The result of the <c>receipts</c> query: a page of transactions, or one of the errors.</summary>
[UnionType]
public interface IReceiptsResponse;
