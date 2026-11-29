namespace playground.API.GraphQL.Paging;

/// <summary>
/// Applies Relay-style cursor pagination to an ordered result set. Cursors are positional offsets, so the source
/// must use a stable ordering between requests. <see cref="Slice{T}"/> pages an in-memory list, while a store that
/// pages in its query (OFFSET/FETCH) uses <see cref="PageRequest.GetWindow"/> and <see cref="BuildPage{T}"/>.
/// </summary>
public static class Paginator
{
    public static Page<T> Slice<T>(IReadOnlyList<T> source, PageRequest request)
    {
        var window = request.GetWindow(source.Count);

        return BuildPage(Copy(source, window), window.Start, source.Count);
    }

    /// <summary>Builds the page for the items found at <paramref name="start"/> in a result set of <paramref name="total"/> items.</summary>
    public static Page<T> BuildPage<T>(IReadOnlyList<T> items, int start, int total)
    {
        if (total == 0)
        {
            return Page<T>.Empty;
        }

        var end = start + items.Count;
        var hasItems = items.Count > 0;
        var pageInfo = new PageInfo(
            HasNextPage: end < total,
            HasPreviousPage: start > 0,
            StartCursor: hasItems ? CursorCodec.Encode(start) : null,
            EndCursor: hasItems ? CursorCodec.Encode(end - 1) : null,
            TotalCount: total);

        return new Page<T>(items, pageInfo, start);
    }

    // Arrays are exposed as a zero-copy segment; any other list is copied once so the page is stable.
    private static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> source, PageWindow window)
    {
        if (window.Count == 0)
        {
            return [];
        }

        if (source is T[] array)
        {
            return new ArraySegment<T>(array, window.Start, window.Count);
        }

        var result = new T[window.Count];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = source[window.Start + i];
        }

        return result;
    }
}
