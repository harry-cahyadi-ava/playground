using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.Data;

/// <summary>
/// A receipt as held by <see cref="InMemoryReceiptRepository"/>: the transaction, plus the values the Digital Receipt
/// Service scopes and filters on that are not part of the transaction itself.
/// </summary>
/// <param name="Transaction">The transaction returned to clients.</param>
/// <param name="CcpId">The CCP id of the customer the receipt belongs to. Null for anonymous purchases, which are never returned.</param>
/// <param name="StoreBrand">
/// The brand of the store as stored by the data source: its <c>ctx</c> code (e.g. <c>SMKT_CS</c>, see
/// <see cref="EnumDataValueConverter"/>), matched by the <c>storeBrand</c> filter.
/// </param>
public sealed record StoredReceipt(
    ReceiptTransaction Transaction,
    string? CcpId,
    string StoreBrand);
