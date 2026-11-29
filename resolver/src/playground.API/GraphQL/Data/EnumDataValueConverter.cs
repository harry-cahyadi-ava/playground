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
public static class EnumDataValueConverter
{
    /// <summary>The <c>@metadata</c> key used for enums without a <see cref="DataValueKeyAttribute"/>.</summary>
    public const string DefaultKey = "id";

    /// <summary>Converts a stored value. Throws <see cref="FormatException"/> when it is not a known value.</summary>
    public static TEnum FromDataValue<TEnum>(string value)
        where TEnum : struct, Enum
        => TryFromDataValue<TEnum>(value, out var result)
            ? result
            : throw new FormatException($"'{value}' is not a known {typeof(TEnum).Name} '{Map<TEnum>.Key}' value.");

    /// <summary>
    /// Converts an optional stored value: null or empty becomes null. Throws <see cref="FormatException"/> when the
    /// value is set but unknown, so bad data is noticed instead of silently dropped.
    /// </summary>
    public static TEnum? FromNullableDataValue<TEnum>(string? value)
        where TEnum : struct, Enum
        => string.IsNullOrEmpty(value) ? null : FromDataValue<TEnum>(value);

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
    public static string ToDataValue<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Map<TEnum>.ByMember.TryGetValue(value, out var dataValue)
            ? dataValue
            : throw new ArgumentOutOfRangeException(nameof(value), value, $"{typeof(TEnum).Name} has no such member.");

    // One instance per enum type, initialised on first use. A member without a value for the key fails fast.
    private static class Map<TEnum>
        where TEnum : struct, Enum
    {
        public static readonly string Key = typeof(TEnum).GetCustomAttribute<DataValueKeyAttribute>()?.Key ?? DefaultKey;

        public static readonly FrozenDictionary<TEnum, string> ByMember = typeof(TEnum)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToFrozenDictionary(
                field => (TEnum)field.GetValue(null)!,
                field => field.GetCustomAttributes<MetadataAttribute>().SingleOrDefault(m => m.Key == Key)?.Value
                    ?? throw new InvalidOperationException($"{typeof(TEnum).Name}.{field.Name} has no @metadata '{Key}' value."));

        public static readonly FrozenDictionary<string, TEnum> ByDataValue = ByMember
            .ToFrozenDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
    }
}
