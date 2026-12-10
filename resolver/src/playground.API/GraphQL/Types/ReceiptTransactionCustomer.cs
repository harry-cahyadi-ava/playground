namespace playground.API.GraphQL.Types;

/// <summary>Represents the customer details captured on a specific transaction within a receipt.</summary>
public sealed record ReceiptTransactionCustomer
{
    /// <summary>The customer entity this receipt is linked to.</summary>
    public Customer? Customer { get; init; }

    /// <summary>The customer's full name associated with the order or receipt.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// The Australian Business Number associated with the customer or business account, where supplied for tax invoice purposes.
    /// </summary>
    public string? Abn { get; init; }

    /// <summary>The customer's email address associated with the order or receipt.</summary>
    public string? Email { get; init; }

    /// <summary>The customer's delivery or click and collect address.</summary>
    public string? Address { get; init; }

    /// <summary>
    /// The customer's business cost centre number used for internal account allocation or reporting, where supplied.
    /// </summary>
    public string? CostCentreNumber { get; init; }

    /// <summary>The purchase order number provided by the customer or business account for invoice reconciliation.</summary>
    public string? PoNumber { get; init; }
}
