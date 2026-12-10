namespace playground.API.GraphQL.Directives;

/// <summary>The keys used with the <c>@metadata</c> directive on enum values (see <see cref="MetadataAttribute"/>).</summary>
public static class MetadataKeys
{
    /// <summary>The identifier of the value; the code the data source stores unless an enum declares another key.</summary>
    public const string Id = "id";

    /// <summary>The brand context identifier used in the Digital Receipt service.</summary>
    public const string Ctx = "ctx";

    /// <summary>The brand's Australian Business Number.</summary>
    public const string Abn = "abn";

    /// <summary>The brand's entity name.</summary>
    public const string Entity = "entity";

    /// <summary>The equivalent sales channel code in the Order subgraph (RAFE), used as <c>Order.salesChannelCode</c>.</summary>
    public const string RafeSalesChannelCode = "rafeSalesChannelCode";
}
