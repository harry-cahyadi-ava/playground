using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;

namespace playground.API.GraphQL.Directives;

/// <summary>Reads the <c>@metadata</c> values declared on enum members with <see cref="MetadataAttribute"/>.</summary>
public static class EnumMetadata
{
    /// <summary>
    /// Gets the value of <paramref name="key"/> on <paramref name="member"/>. Returns false when the member does not
    /// declare that key, which is allowed: a key can apply to only some members of an enum.
    /// </summary>
    public static bool TryGetValue<TEnum>(TEnum member, string key, out string value)
        where TEnum : struct, Enum
        => Lookup<TEnum>.For(key).TryGetValue(member, out value!);

    // One table per enum type and key, built from the attributes on first use.
    private static class Lookup<TEnum>
        where TEnum : struct, Enum
    {
        private static readonly ConcurrentDictionary<string, FrozenDictionary<TEnum, string>> ByKey = new(StringComparer.Ordinal);

        public static FrozenDictionary<TEnum, string> For(string key)
            => ByKey.GetOrAdd(key, static key => typeof(TEnum)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => (Member: (TEnum)field.GetValue(null)!, Metadata: field.GetCustomAttributes<MetadataAttribute>().SingleOrDefault(m => m.Key == key)))
                .Where(entry => entry.Metadata is not null)
                .ToFrozenDictionary(entry => entry.Member, entry => entry.Metadata!.Value));
    }
}
