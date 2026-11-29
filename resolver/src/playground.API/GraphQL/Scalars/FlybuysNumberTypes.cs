using System.Text.Json;
using HotChocolate.Features;
using HotChocolate.Language;
using HotChocolate.Text.Json;
using HotChocolate.Types;

namespace playground.API.GraphQL.Scalars;

/// <summary>
/// Base class for scalars that are a fixed-length string of ASCII digits. The scalar is named after its runtime type.
/// Values are validated when they come from a client; output is passed through untouched so that one malformed
/// upstream value can never fail an otherwise valid receipt.
/// </summary>
public abstract class FixedLengthDigitsType<TRuntime> : ScalarType<TRuntime, StringValueNode>
    where TRuntime : class
{
    private readonly int _length;
    private readonly Func<string, TRuntime> _create;
    private readonly Func<TRuntime, string> _getValue;

    protected FixedLengthDigitsType(int length, string description, Func<string, TRuntime> create, Func<TRuntime, string> getValue)
        : base(typeof(TRuntime).Name)
    {
        _length = length;
        _create = create;
        _getValue = getValue;
        Description = description;
    }

    internal static bool IsValid(ReadOnlySpan<char> value, int length)
    {
        if (value.Length != length)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    protected override TRuntime OnCoerceInputLiteral(StringValueNode valueLiteral)
        => Validate(valueLiteral.Value);

    protected override TRuntime OnCoerceInputValue(JsonElement inputValue, IFeatureProvider context)
        => Validate(inputValue.ValueKind == JsonValueKind.String ? inputValue.GetString() : null);

    protected override void OnCoerceOutputValue(TRuntime runtimeValue, ResultElement resultValue)
        => resultValue.SetStringValue(_getValue(runtimeValue));

    protected override StringValueNode OnValueToLiteral(TRuntime runtimeValue)
        => new(_getValue(runtimeValue));

    private TRuntime Validate(string? value)
        => value is not null && IsValid(value, _length)
            ? _create(value)
            : throw new LeafCoercionException($"{Name} must be exactly {_length} digits.", this);
}

/// <summary>
/// There is a one-to-one mapping between a Flybuys Barcode number and a Flybuys member number.
/// </summary>
public sealed class FlybuysBarcodeNumberType()
    : FixedLengthDigitsType<FlybuysBarcodeNumber>(
        FlybuysBarcodeNumber.Length,
        "The scannable 13-digit EAN-13 Flybuys barcode number.",
        static value => new FlybuysBarcodeNumber(value),
        static number => number.Value);

/// <summary>The 16-digit Flybuys member account number.</summary>
public sealed class FlybuysMemberNumberType()
    : FixedLengthDigitsType<FlybuysMemberNumber>(
        FlybuysMemberNumber.Length,
        "The 16-digit Flybuys member account number.",
        static value => new FlybuysMemberNumber(value),
        static number => number.Value);
