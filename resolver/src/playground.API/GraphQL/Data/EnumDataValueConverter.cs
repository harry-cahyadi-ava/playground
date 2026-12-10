using System.Collections.Frozen;
using System.Reflection;
using playground.API.GraphQL.Directives;

namespace playground.API.GraphQL.Data;

/// <summary>
/// Converts the receipt enums to and from the values stored in the data source. The stored value of each member is
/// the <c>@metadata</c> value of the enum's <see cref="DataValueKeyAttribute"/> key (<see cref="DefaultKey"/> unless
/// declared otherwise), so the mapping lives next to the enum definition and the schema metadata.
/// Lookups are case-insensitive and are built once per enum type.
/// </summary>
/// <remarks>
/// <para>
/// Example: <see cref="Types.ReceiptTransactionStoreBrand"/> is marked <c>[DataValueKey(MetadataKeys.Ctx)]</c>, so
/// a member declared with <c>[Metadata(MetadataKeys.Ctx, "LIQ_LL")]</c> is stored as <c>"LIQ_LL"</c>. Reading
/// <c>"liq_ll"</c> or <c>"LIQ_LL"</c> returns <c>Liquorland</c>, and writing <c>Liquorland</c> returns
/// <c>"LIQ_LL"</c>, exactly as declared.
/// </para>
/// <para>
/// To make an enum convertible, give every member a <see cref="MetadataAttribute"/> for the key, and add a
/// <see cref="DataValueKeyAttribute"/> to the enum if that key is not <see cref="DefaultKey"/>. No changes to this
/// class are needed.
/// </para>
/// <para>
/// Configuration errors fail on the first conversion for that enum type, which surfaces as a
/// <see cref="System.TypeInitializationException"/>. They include a member without a value for the key, a member with two
/// values for the key, and two members whose values differ only by case.
/// </para>
/// </remarks>
public static class EnumDataValueConverter
{
    /// <summary>The <c>@metadata</c> key used for enums without a <see cref="DataValueKeyAttribute"/>.</summary>
    public const string DefaultKey = MetadataKeys.Id;

    /// <summary>Converts a required stored value to its enum member.</summary>
    /// <typeparam name="TEnum">The enum to convert to.</typeparam>
    /// <param name="value">The stored value, matched case-insensitively.</param>
    /// <returns>The member whose stored value matches <paramref name="value"/>.</returns>
    /// <exception cref="FormatException"><paramref name="value"/> is not a known value of <typeparamref name="TEnum"/>.</exception>
    public static TEnum FromDataValue<TEnum>(string value)
        where TEnum : struct, Enum
        => TryFromDataValue<TEnum>(value, out var result)
            ? result
            : throw new FormatException($"'{value}' is not a known {typeof(TEnum).Name} '{Map<TEnum>.Key}' value.");

    /// <summary>
    /// Converts an optional stored value: null or empty becomes null. Throws <see cref="FormatException"/> when the
    /// value is set but unknown, so bad data is noticed instead of silently dropped.
    /// </summary>
    /// <typeparam name="TEnum">The enum to convert to.</typeparam>
    /// <param name="value">The stored value, matched case-insensitively. May be null or empty.</param>
    /// <returns>The matching member, or <see langword="null"/> when <paramref name="value"/> is null or empty.</returns>
    /// <exception cref="FormatException"><paramref name="value"/> is set but not a known value of <typeparamref name="TEnum"/>.</exception>
    public static TEnum? FromNullableDataValue<TEnum>(string? value)
        where TEnum : struct, Enum
        => string.IsNullOrEmpty(value) ? null : FromDataValue<TEnum>(value);

    /// <summary>
    /// Tries to convert a stored value to its enum member without throwing. Use this when an unknown value is
    /// expected and the caller has a fallback.
    /// </summary>
    /// <typeparam name="TEnum">The enum to convert to.</typeparam>
    /// <param name="value">The stored value, matched case-insensitively.</param>
    /// <param name="result">The matching member, or <see langword="default"/> when there is no match.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> is a known value; otherwise <see langword="false"/>, including for <see langword="null"/>.</returns>
    public static bool TryFromDataValue<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        if (value is not null && Map<TEnum>.ByDataValue.TryGetValue(value, out result))
        {
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Converts a member to its stored value, e.g. for sending a filter to the data source.</summary>
    /// <typeparam name="TEnum">The enum to convert from.</typeparam>
    /// <param name="value">The member to convert.</param>
    /// <returns>The stored value exactly as declared in the member's <c>@metadata</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not a declared member, e.g. <c>(TEnum)999</c>.</exception>
    public static string ToDataValue<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Map<TEnum>.ByMember.TryGetValue(value, out var dataValue)
            ? dataValue
            : throw new ArgumentOutOfRangeException(nameof(value), value, $"{typeof(TEnum).Name} has no such member.");

    /// <summary>
    /// The lookup tables for one enum type. The runtime keeps a separate set of static fields for each
    /// <typeparamref name="TEnum"/> and initialises them once, on first use, in a thread-safe way. That makes this a
    /// lock-free cache in which the reflection cost is paid once per enum type.
    /// </summary>
    /// <remarks>
    /// Field order matters: static fields initialise top to bottom, so <see cref="Key"/> must come before
    /// <see cref="ByMember"/>, which must come before <see cref="ByDataValue"/>.
    /// </remarks>
    private static class Map<TEnum>
        where TEnum : struct, Enum
    {
        /// <summary>The <c>@metadata</c> key whose value is stored, from <see cref="DataValueKeyAttribute"/> or <see cref="DefaultKey"/>.</summary>
        public static readonly string Key = typeof(TEnum).GetCustomAttribute<DataValueKeyAttribute>()?.Key ?? DefaultKey;

        /// <summary>
        /// Member to stored value, built by reflecting over the enum's fields. Each enum member is a public static
        /// field. <c>SingleOrDefault</c> throws when a member declares the key twice, and a missing value throws
        /// <see cref="InvalidOperationException"/>.
        /// </summary>
        public static readonly FrozenDictionary<TEnum, string> ByMember = typeof(TEnum)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToFrozenDictionary(
                field => (TEnum)field.GetValue(null)!,
                field => field.GetCustomAttributes<MetadataAttribute>().SingleOrDefault(m => m.Key == Key)?.Value
                    ?? throw new InvalidOperationException($"{typeof(TEnum).Name}.{field.Name} has no @metadata '{Key}' value."));

        /// <summary>
        /// Stored value to member, the reverse of <see cref="ByMember"/>, compared case-insensitively. Building it
        /// throws when two members have stored values that differ only by case.
        /// </summary>
        public static readonly FrozenDictionary<string, TEnum> ByDataValue = ByMember
            .ToFrozenDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
    }
}
