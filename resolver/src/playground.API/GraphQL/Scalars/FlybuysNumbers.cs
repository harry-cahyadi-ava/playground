namespace playground.API.GraphQL.Scalars;

/// <summary>The scannable 13-digit EAN-13 Flybuys barcode number.</summary>
public sealed record FlybuysBarcodeNumber(string Value)
{
    public const int Length = 13;

    public override string ToString() => Value;
}

/// <summary>The 16-digit Flybuys member account number.</summary>
public sealed record FlybuysMemberNumber(string Value)
{
    public const int Length = 16;

    public override string ToString() => Value;
}
