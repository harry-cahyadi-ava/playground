using playground.API.GraphQL.Types;

namespace playground.API.GraphQL.Paging;

/// <summary>The range of positions, within the full ordered result set, that a page covers.</summary>
/// <param name="Start">The position of the first item of the page.</param>
/// <param name="Count">The number of items in the page.</param>
public readonly record struct PageWindow(int Start, int Count);

/// <summary>
/// Validated, decoded pagination arguments. Building one from client input is the only place pagination can fail,
/// so invalid arguments are rejected before any data is fetched.
/// </summary>
/// <param name="First">The number of items to take from the start of the window.</param>
/// <param name="Last">The number of items to take from the end of the window.</param>
/// <param name="After">The position decoded from the <c>after</c> cursor.</param>
/// <param name="Before">The position decoded from the <c>before</c> cursor.</param>
public readonly record struct PageRequest(int? First = null, int? Last = null, int? After = null, int? Before = null)
{
    /// <summary>
    /// Validates the client's arguments. Without an explicit size the default page size is used.
    /// Throws <see cref="InvalidPaginationException"/> when a size is out of range or a cursor is malformed.
    /// </summary>
    public static PageRequest From(ReceiptPaginationInput? input, PaginationOptions options)
    {
        var first = ValidateSize(input?.First, "first", options);
        var last = ValidateSize(input?.Last, "last", options);

        return new PageRequest(
            First: first is null && last is null ? options.DefaultPageSize : first,
            Last: last,
            After: DecodeCursor(input?.After, "after"),
            Before: DecodeCursor(input?.Before, "before"));
    }

    /// <summary>Works out which positions the request selects from a result set of <paramref name="total"/> items.</summary>
    public PageWindow GetWindow(int total)
    {
        // The window is [start, end). Cursors narrow it, then first/last trim it, in the order Relay specifies.
        // An "after" cursor at or beyond the end yields an empty window rather than an error.
        var start = After is { } after ? (int)Math.Min((long)after + 1, total) : 0;
        var end = Before is { } before ? Math.Min(before, total) : total;

        end = Math.Max(start, end);

        if (First is { } first)
        {
            end = Math.Min(end, start + first);
        }

        if (Last is { } last)
        {
            start = Math.Max(start, end - last);
        }

        return new PageWindow(start, end - start);
    }

    private static int? ValidateSize(int? size, string argument, PaginationOptions options)
        => size is null || (size >= 0 && size <= options.MaxPageSize)
            ? size
            : throw new InvalidPaginationException($"The argument '{argument}' must be between 0 and {options.MaxPageSize}.");

    private static int? DecodeCursor(string? cursor, string argument)
        => cursor is null
            ? null
            : CursorCodec.TryDecode(cursor, out var index)
                ? index
                : throw new InvalidPaginationException($"The cursor supplied for '{argument}' is not valid.");
}
