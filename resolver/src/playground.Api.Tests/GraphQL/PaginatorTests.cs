
namespace playground.Api.Tests.GraphQL;

public sealed class PaginatorTests
{
    private static readonly PaginationOptions Options = new() { DefaultPageSize = 5, MaxPageSize = 10 };

    private static int[] Numbers(int count) => Enumerable.Range(1, count).ToArray();

    private static string CursorOf(int index) => CursorCodec.Encode(index);

    private static Page<int> Slice(IReadOnlyList<int> source, ReceiptPaginationInput? input = null)
        => Paginator.Slice(source, PageRequest.From(input, Options));

    [Fact]
    public void Slice_WhenNoArgumentsAreGiven_ReturnsDefaultPageSize()
    {
        var page = Slice(Numbers(12));

        Assert.Equal([1, 2, 3, 4, 5], page.Items);
        Assert.True(page.PageInfo.HasNextPage);
        Assert.False(page.PageInfo.HasPreviousPage);
        Assert.Equal(12, page.PageInfo.TotalCount);
    }

    [Fact]
    public void Slice_WhenFirstIsGiven_LimitsPageAndReportsCursors()
    {
        var page = Slice(Numbers(6), new() { First = 3 });

        Assert.Equal([1, 2, 3], page.Items);
        Assert.Equal(CursorOf(0), page.PageInfo.StartCursor);
        Assert.Equal(CursorOf(2), page.PageInfo.EndCursor);
        Assert.True(page.PageInfo.HasNextPage);
    }

    [Fact]
    public void Slice_WhenFollowingEndCursors_VisitsEveryItemOnce()
    {
        var visited = new List<int>();
        string? after = null;
        Page<int> page;

        do
        {
            page = Slice(Numbers(11), new() { First = 4, After = after });
            visited.AddRange(page.Items);
            after = page.PageInfo.EndCursor;
        }
        while (page.PageInfo.HasNextPage);

        Assert.Equal(Numbers(11), visited);
    }

    [Fact]
    public void Slice_WhenLastAndBeforeAreGiven_ReturnsItemsPrecedingTheCursor()
    {
        var page = Slice(Numbers(6), new() { Last = 2, Before = CursorOf(4) });

        Assert.Equal([3, 4], page.Items);
        Assert.True(page.PageInfo.HasPreviousPage);
        Assert.True(page.PageInfo.HasNextPage);
    }

    [Fact]
    public void Slice_WhenOnlyLastIsGiven_ReturnsFinalItems()
    {
        var page = Slice(Numbers(6), new() { Last = 2 });

        Assert.Equal([5, 6], page.Items);
        Assert.False(page.PageInfo.HasNextPage);
    }

    [Fact]
    public void Slice_WhenFirstAndLastAreGiven_AppliesFirstThenLast()
        => Assert.Equal([5, 6], Slice(Numbers(10), new() { First = 6, Last = 2 }).Items);

    [Fact]
    public void Slice_WhenAfterIsBeyondTheEnd_ReturnsEmptyPageWithoutCursors()
    {
        var page = Slice(Numbers(3), new() { After = CursorOf(int.MaxValue) });

        Assert.Empty(page.Items);
        Assert.Null(page.PageInfo.StartCursor);
        Assert.Null(page.PageInfo.EndCursor);
        Assert.False(page.PageInfo.HasNextPage);
        Assert.Equal(3, page.PageInfo.TotalCount);
    }

    [Fact]
    public void Slice_WhenFirstIsZero_ReturnsNoItemsAndReportsNextPage()
    {
        var page = Slice(Numbers(3), new() { First = 0 });

        Assert.Empty(page.Items);
        Assert.True(page.PageInfo.HasNextPage);
    }

    [Fact]
    public void ToEdges_WhenPagingBackwards_UsesPositionInTheFullList()
    {
        var page = Slice(Numbers(6), new() { Last = 2 });

        var edges = page.ToEdges((cursor, number) => (cursor, number));

        Assert.Equal([(CursorOf(4), 5), (CursorOf(5), 6)], edges);
        Assert.Equal(page.PageInfo.StartCursor, edges[0].cursor);
        Assert.Equal(page.PageInfo.EndCursor, edges[^1].cursor);
    }

    [Fact]
    public void Slice_WhenSourceIsNotAnArray_CopiesItemsIndependentlyOfSource()
    {
        var source = new List<int>(Numbers(4));

        var page = Slice(source, new() { First = 2 });
        source[0] = 99;

        Assert.Equal([1, 2], page.Items);
    }

    [Fact]
    public void BuildPage_WhenGivenAFetchedWindow_MatchesSlicingTheWholeList()
    {
        var source = Numbers(11);
        var request = PageRequest.From(new() { Last = 3, Before = CursorOf(8) }, Options);

        var window = request.GetWindow(source.Length);
        var built = Paginator.BuildPage(source[window.Start..(window.Start + window.Count)], window.Start, source.Length);
        var sliced = Paginator.Slice(source, request);

        Assert.Equal(sliced.Items, built.Items);
        Assert.Equal(sliced.PageInfo, built.PageInfo);
        Assert.Equal(sliced.Offset, built.Offset);
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(11, null)]
    [InlineData(null, -1)]
    [InlineData(null, 11)]
    public void From_WhenSizeIsOutOfRange_ThrowsInvalidPaginationException(int? first, int? last)
    {
        var exception = Assert.Throws<InvalidPaginationException>(
            () => PageRequest.From(new() { First = first, Last = last }, Options));

        Assert.Contains("between 0 and 10", exception.Message);
    }

    [Fact]
    public void Slice_WhenFirstEqualsMaxPageSize_ReturnsFullPage()
        => Assert.Equal(10, Slice(Numbers(20), new() { First = 10 }).Items.Count);

    [Theory]
    [InlineData("garbage", null, "after")]
    [InlineData(null, "garbage", "before")]
    public void From_WhenCursorIsInvalid_ThrowsInvalidPaginationException(string? after, string? before, string argument)
    {
        var exception = Assert.Throws<InvalidPaginationException>(
            () => PageRequest.From(new() { After = after, Before = before }, Options));

        Assert.Contains($"'{argument}'", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public void Encode_WhenDecoded_ReturnsOriginalIndex(int index)
    {
        var cursor = CursorCodec.Encode(index);

        Assert.True(CursorCodec.TryDecode(cursor, out var decoded));
        Assert.Equal(index, decoded);
        Assert.DoesNotContain('=', cursor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a cursor!")]
    [InlineData("YWJj")] // "abc": valid Base64Url, but not the cursor payload format
    [InlineData("bzotMQ")] // "o:-1": negative offsets are rejected
    [InlineData("bzorMQ")] // "o:+1": signs are rejected
    [InlineData("bzphYmM")] // "o:abc": offset is not a number
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")] // longer than any valid cursor
    public void TryDecode_WhenCursorIsMalformed_ReturnsFalse(string? cursor)
        => Assert.False(CursorCodec.TryDecode(cursor, out _));
}
