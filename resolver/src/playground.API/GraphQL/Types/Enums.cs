using playground.API.GraphQL.Data;
using playground.API.GraphQL.Directives;

namespace playground.API.GraphQL.Types;

// GraphQL enum names come from the C# type names and enum values from the member names (PascalCase -> UPPER_SNAKE_CASE).
// The data source stores each member by its "id" metadata (see EnumDataValueConverter), unless the enum declares
// another key with [DataValueKey].

/// <summary>The sales channel of the receipt.</summary>
public enum ReceiptTransactionSalesChannel
{
    [Metadata("id", "CS")]
    ColesSupermarket,

    [Metadata("id", "CO_CS")]
    ColesOnline,
}

/// <summary>The types of invoice associated with a transaction.</summary>
public enum ReceiptTransactionInvoiceType
{
    [Metadata("id", "CREATED")]
    Creation,

    [Metadata("id", "AMENDED")]
    Amendment,

    [Metadata("id", "REDELIVERED")]
    Redelivery,

    [Metadata("id", "REFUNDED")]
    Refund,

    [Metadata("id", "COLESPLUS_SUBSCRIPTION")]
    ColesplusSubscription,

    [Metadata("id", "COLESPLUS_SUBSCRIPTION_REFUNDED")]
    ColesplusSubscriptionRefund,
}

/// <summary>The receipt transaction item unit of measure.</summary>
public enum ReceiptTransactionItemUom
{
    [Metadata("id", "ea")]
    Each,

    [Metadata("id", "g")]
    Grams,
}

/// <summary>Represents the types of quantity measurements for a transaction item.</summary>
public enum ReceiptTransactionItemQuantityType
{
    [Metadata("id", "0")]
    Count,

    [Metadata("id", "1")]
    Weighted,
}

/// <summary>The brand which identifies which retail chain the store belongs to.</summary>
/// <remarks>Stored in the data source by its <c>ctx</c> (Digital Receipt service context) metadata.</remarks>
[DataValueKey("ctx")]
public enum ReceiptTransactionStoreBrand
{
    [Metadata("abn", "78 104 811 216")]
    [Metadata("ctx", "CEXP_CE")]
    [Metadata("entity", "Eureka Operations Pty Ltd")]
    [Metadata("id", "1")]
    ColesExpress,

    [Metadata("abn", "45 004 189 708")]
    [Metadata("ctx", "SMKT_CS")]
    [Metadata("entity", "COLES SUPERMARKETS AUSTRALIA PTY LTD")]
    [Metadata("id", "2")]
    ColesSupermarket,

    [Metadata("abn", "82 007 512 414")]
    [Metadata("ctx", "LIQ_LL")]
    [Metadata("entity", "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata("id", "3")]
    Liquorland,

    [Metadata("abn", "82 007 512 414")]
    [Metadata("ctx", "LIQ_1C")]
    [Metadata("entity", "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata("id", "4")]
    FirstChoiceLiquor,

    [Metadata("abn", "82 007 512 414")]
    [Metadata("ctx", "LIQ_VC")]
    [Metadata("entity", "LIQUORLAND (AUSTRALIA) PTY. LTD.")]
    [Metadata("id", "5")]
    VintageCellars,
}
