using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>An item within a transaction.</summary>
public sealed record ReceiptTransactionItem
{
    /// <summary>The properties of the transaction item captured at the time of the transaction.</summary>
    public required IReceiptTransactionItemDetails Details { get; init; }

    /// <summary>
    /// The promotion applied to the item.
    /// This field will be null if no promotion was applied to the item.
    /// </summary>
    public ReceiptTransactionItemPromotion? Promotion { get; init; }

    /// <summary>The substitutions applied to the item.</summary>
    public IReadOnlyList<ReceiptTransactionItemProduct> Substitutions { get; init; } = [];
}

/// <summary>Either a purchased product or a bag line-item.</summary>
[UnionType]
public interface IReceiptTransactionItemDetails;

/// <summary>
/// The details of the purchased product.
/// Static properties (name, price) reflect what the customer saw at the time of purchase, while dynamic
/// properties (description, restrictions, images) can be queried from the current state of the product
/// through the <c>product</c> reference.
/// </summary>
public sealed record ReceiptTransactionItemProduct : IReceiptTransactionItemDetails
{
    /// <summary>
    /// The merchandise product reference for this product.
    /// This allows frontend clients to query dynamic product information.
    /// </summary>
    public required MerchandiseProduct Product { get; init; }

    /// <summary>The (static) name of the product, as shown to the customer at the time of purchase.</summary>
    public required string Name { get; init; }

    /// <summary>The picked (Online)/purchased (In-store) quantity recorded on the receipt.</summary>
    public required double Quantity { get; init; }

    /// <summary>
    /// The quantity the customer originally requested.
    /// This would be null for In-store transactions.
    /// </summary>
    public double? QuantityOrdered { get; init; }

    /// <summary>Indicates how a product's quantity is measured.</summary>
    public ReceiptTransactionItemQuantityType? QuantityType { get; init; }

    /// <summary>The price per single unit of the product.</summary>
    public required decimal UnitPrice { get; init; }

    /// <summary>The standard unit used to measure the item.</summary>
    public ReceiptTransactionItemUom? Uom { get; init; }

    /// <summary>The total price charged for the product.</summary>
    public required decimal TotalPrice { get; init; }

    /// <summary>Indicates whether the product is a return.</summary>
    public bool IsReturn { get; init; }

    /// <summary>Indicates whether the product has an applicable tax rate.</summary>
    public bool Taxable { get; init; }

    /// <summary>The comments captured for this product.</summary>
    public string? Comments { get; init; }

    /// <summary>
    /// The compliance text required for tobacco products.
    /// This will be null if it is not a tobacco product.
    /// </summary>
    public string? TobaccoText { get; init; }
}

/// <summary>A bag charged as a line-item in the transaction.</summary>
public sealed record ReceiptTransactionItemBag : IReceiptTransactionItemDetails
{
    /// <summary>
    /// The merchandise product reference for this product.
    /// This allows frontend clients to query dynamic product information.
    /// </summary>
    public required MerchandiseProduct Product { get; init; }

    /// <summary>The number of bags charged.</summary>
    public required double Quantity { get; init; }

    /// <summary>The price per single bag.</summary>
    public required decimal UnitPrice { get; init; }

    /// <summary>The total price charged for the bags.</summary>
    public required decimal TotalPrice { get; init; }
}

/// <summary>The properties of the promotion attached to a transaction item.</summary>
public sealed record ReceiptTransactionItemPromotion
{
    public string? Type { get; init; }

    public required decimal OriginalUnitPrice { get; init; }
}
