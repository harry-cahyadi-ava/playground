using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>A payment made towards a transaction.</summary>
public sealed record ReceiptTransactionPayment
{
    /// <summary>
    /// The total amount paid by the customer for the transaction.
    /// In-store: transaction.tenders[].amount. Online: transaction.payments[].purchaseAmount.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    /// Details of the payment method or card used for this payment, such as payment type, card scheme, and truncated card number.
    /// </summary>
    public required ReceiptTransactionPaymentMethod PaymentMethod { get; init; }

    /// <summary>
    /// The amount refunded back to the customer for returned, cancelled, or adjusted items in the transaction.
    /// This field will be null if nothing was refunded.
    /// </summary>
    public decimal? RefundAmount { get; init; }

    /// <summary>
    /// The cash-out amount requested and dispensed to the customer as part of the payment transaction.
    /// This field will be null if there was no cash-out. Applicable for in-store transactions only.
    /// </summary>
    public decimal? CashOutAmount { get; init; }

    /// <summary>
    /// Indicates whether change was given back to the customer for this transaction.
    /// Applicable for in-store transactions, where payment is made in cash.
    /// </summary>
    public bool? ChangeReturned { get; init; }

    /// <summary>
    /// The cash-back amount requested and dispensed to the customer as part of this transaction.
    /// Applicable for in-store transactions only.
    /// </summary>
    public decimal? CashBackAmount { get; init; }

    /// <summary>
    /// Indicates whether Australian cash rounding was applied to this tender, rounding the payable amount to the
    /// nearest 5 cents where applicable. Applicable for in-store transactions only.
    /// </summary>
    public bool? CashRoundingApplied { get; init; }

    /// <summary>
    /// Additional payment processing metadata captured from the merchant, terminal, card, or authorisation response for this payment.
    /// </summary>
    public ReceiptTransactionPaymentMetadata? Metadata { get; init; }
}

/// <summary>The payment method or card details used for a payment.</summary>
public sealed record ReceiptTransactionPaymentMethod
{
    /// <summary>The payment method type (e.g. CARD, CASH, GIFT CARD, etc).</summary>
    public string? Type { get; init; }

    /// <summary>
    /// The card scheme (e.g. VISA, MASTER CARD, AMEX, etc) used for card payments.
    /// This field will be null for non-card payments.
    /// </summary>
    public string? Scheme { get; init; }

    /// <summary>
    /// The masked or truncated card number shown on the transaction, typically containing only the last few digits.
    /// This field will be null for non-card payments.
    /// </summary>
    public string? CardEndingNumber { get; init; }

    /// <summary>The tender identifier (transaction.tenders[].tenderId).</summary>
    [ID]
    public required string TenderId { get; init; }
}

/// <summary>Additional merchant, terminal, card and authorisation metadata captured for a payment.</summary>
public sealed record ReceiptTransactionPaymentMetadata
{
    public string? MerchantName { get; init; }

    public string? MerchantState { get; init; }

    public string? MerchantCountry { get; init; }

    public DateTimeOffset? TransactionDate { get; init; }

    public string? MerchantNumber { get; init; }

    public string? CatId { get; init; }

    public string? DebitAccountType { get; init; }

    public string? CardSequenceNumber { get; init; }

    public string? AppLabel { get; init; }

    public string? Atc { get; init; }

    public string? Aid { get; init; }

    public string? Rrn { get; init; }

    public string? AuthorizationCode { get; init; }

    public string? ResponseCode { get; init; }

    public string? ResponseMessage { get; init; }
}
