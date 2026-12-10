using playground.API.GraphQL.Directives;
using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.Data;

/// <summary>
/// Builds <see cref="Order"/> references that the Order subgraph can resolve. Its key includes the sales channel code,
/// and the Order subgraph uses its own codes (e.g. <c>COL</c>) rather than the ones stored here (e.g. <c>CO_CS</c>), so
/// the stored code is translated through the sales channel's <c>rafeSalesChannelCode</c> metadata.
/// </summary>
public static class OrderReferences
{
    /// <summary>The Order reference for an order stored with this subgraph's sales channel code.</summary>
    public static Order Create(string salesChannelOrderId, string storedSalesChannelCode)
        => new(salesChannelOrderId, ToOrderSalesChannelCode(storedSalesChannelCode));

    /// <summary>
    /// Translates a stored sales channel code (e.g. <c>CO_CS</c>) to the Order subgraph's code (e.g. <c>COL</c>).
    /// A code without a known sales channel, or a channel without an Order subgraph equivalent, is passed through unchanged.
    /// </summary>
    public static string ToOrderSalesChannelCode(string storedSalesChannelCode)
        => EnumDataValueConverter.TryFromDataValue<ReceiptTransactionSalesChannel>(storedSalesChannelCode, out var channel)
            && EnumMetadata.TryGetValue(channel, MetadataKeys.RafeSalesChannelCode, out var orderCode)
                ? orderCode
                : storedSalesChannelCode;
}
