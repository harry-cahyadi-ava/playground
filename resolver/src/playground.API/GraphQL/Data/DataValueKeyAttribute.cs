namespace playground.API.GraphQL.Data;

/// <summary>
/// Declares which <c>@metadata</c> key holds the value an enum is stored as in the data source.
/// Enums without it are stored by their <see cref="EnumDataValueConverter.DefaultKey"/> metadata.
/// </summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class DataValueKeyAttribute(string key) : Attribute
{
    public string Key { get; } = key;
}
