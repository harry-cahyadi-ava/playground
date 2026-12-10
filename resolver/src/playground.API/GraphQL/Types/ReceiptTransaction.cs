using playground.API.GraphQL.Scalars;
using HotChocolate;
using HotChocolate.ApolloFederation.Types;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>
/// A receipt for an in-store or online purchase. It is a federation entity: other subgraphs can reference it by
/// <see cref="Id"/>, which is resolved by <see cref="ResolveReferenceAsync"/>.
/// </summary>
[Key("id")]
public sealed partial record ReceiptTransaction
{
    /// <summary>
    /// The unique identifier for a transaction (supplied by TP).
    /// In-store: transaction barcode (composite numeric reference for a POS transaction).
    /// Online: TP invoice XML file name (e.g. ea164854369_100821).
    /// </summary>
    [ID]
    public required string Id { get; init; }

    /// <summary>
    /// The unique identifier for a purchase.
    /// In-store: TP transaction number. Online: RAFE order id (identical to Order.OrderId in the Order subgraph).
    /// </summary>
    [ID]
    public required string ReceiptId { get; init; }

    /// <summary>
    /// The online order associated with this transaction.
    /// Null if the transaction does not have an associated order (e.g. if it is for an in-store purchase).
    /// Multiple transactions may exist for the same order when items from it were returned.
    /// </summary>
    public Order? Order { get; init; }

    /// <summary>
    /// The store at which the transaction was made.
    /// This is a reference to Store entity based on the Store Id passed by TP.
    /// </summary>
    public required Store FulfilmentStore { get; init; }

    /// <summary>
    /// The customer associated with this transaction.
    /// Null if the transaction does not have an associated customer (e.g. if it is an anonymous in-store purchase).
    /// </summary>
    public ReceiptTransactionCustomer? Customer { get; init; }

    /// <summary>The date and time when the transaction was processed.</summary>
    public required DateTimeOffset ProcessedAt { get; init; }

    /// <summary>The payments associated with the transaction.</summary>
    public IReadOnlyList<ReceiptTransactionPayment> Payments { get; init; } = [];

    /// <summary>
    /// The sales channel for this transaction.
    /// This indicates whether the transaction was conducted in-store or online.
    /// </summary>
    public ReceiptTransactionSalesChannel? SalesChannel { get; init; }

    /// <summary>The transaction amount (broken down into its various components).</summary>
    public required ReceiptTransactionAmount Amount { get; init; }

    /// <summary>The properties of the transaction related to Flybuys.</summary>
    public ReceiptTransactionFlybuys? Flybuys { get; init; }

    /// <summary>
    /// The invoice type for this transaction.
    /// Null for in-store transactions or if it doesn't have an associated online invoice type.
    /// </summary>
    public ReceiptTransactionInvoiceType? InvoiceType { get; init; }

    /// <summary>
    /// Indicates whether a tax invoice is available for this transaction, i.e. whether a PDF version can be
    /// downloaded through the /transactions/{transactionId}/document endpoint.
    /// </summary>
    public bool IsTaxInvoiceAvailable { get; init; }

    /// <summary>Indicates whether this transaction contains only items being returned.</summary>
    public bool IsReturn { get; init; }

    /// <summary>
    /// The items in the order they appear on the transaction. Exposed through the paged <c>items</c> field
    /// (see <see cref="ReceiptTransactionNode"/>), so the plain list is not a field itself.
    /// </summary>
    [GraphQLIgnore]
    public IReadOnlyList<ReceiptTransactionItem> Items { get; init; } = [];
}

/// <summary>The transaction amount (broken down into its various components).</summary>
public sealed record ReceiptTransactionAmount
{
    /// <summary>The total amount of the transaction.</summary>
    public required decimal Total { get; init; }

    /// <summary>The GST component of the total amount.</summary>
    public required decimal Gst { get; init; }

    /// <summary>The amount that the total amount was reduced by through the application of promotions.</summary>
    public required decimal Savings { get; init; }

    /// <summary>The shipping charge component of the total amount.</summary>
    public required decimal ShippingCharge { get; init; }

    /// <summary>The amount that the total amount was reduced by through Coles Financial Services discounts.</summary>
    public required decimal FinancialServicesDiscount { get; init; }

    /// <summary>The amount that the total amount was reduced by through the application of a loyalty card.</summary>
    public required decimal LoyaltyDiscount { get; init; }

    /// <summary>The amount that the total amount was reduced by through the application of a team member card.</summary>
    public required decimal TeamMemberDiscount { get; init; }
}

/// <summary>The properties of the transaction related to Flybuys.</summary>
public sealed record ReceiptTransactionFlybuys
{
    /// <summary>The scannable 13-digit EAN-13 barcode number of the Flybuys card attached to the transaction.</summary>
    public FlybuysBarcodeNumber? Barcode { get; init; }

    /// <summary>
    /// Flybuys card barcode number (associated with a team member, e.g. Coles employee account) attached to the transaction.
    /// </summary>
    public FlybuysBarcodeNumber? TeamMemberBarcode { get; init; }

    /// <summary>The customer's 16-digit Flybuys member account number.</summary>
    public FlybuysMemberNumber? MemberNumber { get; init; }

    /// <summary>
    /// The standard (base) Flybuys loyalty points earned by a customer on a transaction, excluding any additional
    /// promotional or campaign bonus points.
    /// </summary>
    public int? BasePointsEarned { get; init; }

    /// <summary>
    /// The additional, promotional Flybuys loyalty points awarded to a customer for a transaction on top of their
    /// standard (base) points.
    /// </summary>
    public int? BonusPointsEarned { get; init; }

    /// <summary>
    /// The number of Flybuys points converted or redeemed by the customer to pay toward the order total for the transaction.
    /// </summary>
    public int? PointsRedeemed { get; init; }

    /// <summary>
    /// The points subtracted, or clawed back, from the transaction/loyalty account, typically when items are
    /// returned, refunded or cancelled post-purchase.
    /// </summary>
    public int? PointsDeducted { get; init; }
}
