using playground.API.GraphQL.Data;
using playground.API.GraphQL.Directives;

namespace playground.API.GraphQL.Types;

// GraphQL enum names come from the C# type names and enum values from the member names (PascalCase -> UPPER_SNAKE_CASE).
// The data source stores each member by its "id" metadata (see EnumDataValueConverter), unless the enum declares
// another key with [DataValueKey].

/// <summary>The sales channel of the receipt.</summary>
/// <remarks>
/// <c>rafeSalesChannelCode</c> is the Order subgraph's code for the same channel (see
/// <see cref="Data.OrderReferences"/>); channels without an Order subgraph equivalent have none.
/// </remarks>
public enum ReceiptTransactionSalesChannel
{
    [Metadata(MetadataKeys.Id, "CS")]
    BrickMortar,

    [Metadata(MetadataKeys.Id, "CO_CS")]
    [Metadata(MetadataKeys.RafeSalesChannelCode, "COL")]
    ColesOnline,
}

/// <summary>The types of invoice associated with a transaction.</summary>
public enum ReceiptTransactionInvoiceType
{
    [Metadata(MetadataKeys.Id, "CREATED")]
    Creation,

    [Metadata(MetadataKeys.Id, "AMENDED")]
    Amendment,

    [Metadata(MetadataKeys.Id, "REDELIVERED")]
    Redelivery,

    [Metadata(MetadataKeys.Id, "REFUNDED")]
    Refund,

    [Metadata(MetadataKeys.Id, "COLESPLUS_SUBSCRIPTION")]
    ColesplusSubscription,

    [Metadata(MetadataKeys.Id, "COLESPLUS_SUBSCRIPTION_REFUNDED")]
    ColesplusSubscriptionRefund,
}

/// <summary>The receipt transaction item unit of measure.</summary>
public enum ReceiptTransactionItemUom
{
    [Metadata(MetadataKeys.Id, "ea")]
    Each,

    [Metadata(MetadataKeys.Id, "g")]
    Grams,
}

/// <summary>Represents the types of quantity measurements for a transaction item.</summary>
public enum ReceiptTransactionItemQuantityType
{
    [Metadata(MetadataKeys.Id, "0")]
    Count,

    [Metadata(MetadataKeys.Id, "1")]
    Weighted,
}

/// <summary>The brand which identifies which retail chain the store belongs to.</summary>
/// <remarks>Stored in the data source by its <c>ctx</c> (Digital Receipt service context) metadata.</remarks>
[DataValueKey(MetadataKeys.Ctx)]
public enum ReceiptTransactionStoreBrand
{
    [Metadata(MetadataKeys.Abn, "78 104 811 216")]
    [Metadata(MetadataKeys.Ctx, "CEXP_CE")]
    [Metadata(MetadataKeys.Entity, "Eureka Operations Pty Ltd")]
    [Metadata(MetadataKeys.Id, "1")]
    ColesExpress,

    [Metadata(MetadataKeys.Abn, "45 004 189 708")]
    [Metadata(MetadataKeys.Ctx, "SMKT_CS")]
    [Metadata(MetadataKeys.Entity, "COLES SUPERMARKETS AUSTRALIA PTY LTD")]
    [Metadata(MetadataKeys.Id, "2")]
    ColesSupermarket,

    [Metadata(MetadataKeys.Abn, "82 007 512 414")]
    [Metadata(MetadataKeys.Ctx, "LIQ_LL")]
    [Metadata(MetadataKeys.Entity, "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata(MetadataKeys.Id, "3")]
    Liquorland,

    [Metadata(MetadataKeys.Abn, "82 007 512 414")]
    [Metadata(MetadataKeys.Ctx, "LIQ_1C")]
    [Metadata(MetadataKeys.Entity, "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata(MetadataKeys.Id, "4")]
    FirstChoiceLiquor,

    [Metadata(MetadataKeys.Abn, "82 007 512 414")]
    [Metadata(MetadataKeys.Ctx, "LIQ_VC")]
    [Metadata(MetadataKeys.Entity, "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata(MetadataKeys.Id, "5")]
    VintageCellars,
}
