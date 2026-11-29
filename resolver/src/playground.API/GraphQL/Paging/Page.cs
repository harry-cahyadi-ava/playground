namespace playground.API.GraphQL.Paging;

/// <summary>A page of items together with the details describing its position in the full result set.</summary>
/// <param name="Items">The items in the page.</param>
/// <param name="PageInfo">The details about the page.</param>
/// <param name="Offset">The position of the first item of the page within the full result set.</param>
public sealed record Page<T>(IReadOnlyList<T> Items, PageInfo PageInfo, int Offset)
{
    /// <summary>A shared page with no items, for results that matched nothing.</summary>
    public static Page<T> Empty { get; } = new([], new PageInfo(false, false, null, null, 0), 0);

    /// <summary>Projects the items of the page, keeping its position and page info.</summary>
    public Page<TResult> Map<TResult>(Func<T, TResult> selector)
    {
        var items = new TResult[Items.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = selector(Items[i]);
        }

        return new Page<TResult>(items, PageInfo, Offset);
    }

    /// <summary>Wraps every item in an edge that carries the cursor of that item.</summary>
    public IReadOnlyList<TEdge> ToEdges<TEdge>(Func<string, T, TEdge> createEdge)
    {
        if (Items.Count == 0)
        {
            return [];
        }

        var edges = new TEdge[Items.Count];
        for (var i = 0; i < edges.Length; i++)
        {
            edges[i] = createEdge(CursorCodec.Encode(Offset + i), Items[i]);
        }

        return edges;
    }
}
