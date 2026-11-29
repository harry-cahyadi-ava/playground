
namespace playground.Api.Tests.GraphQL;

/// <summary>
/// Wraps a real repository and records every call, so tests can assert which customer was queried and that
/// DataLoaders really collapse many lookups into few round trips.
/// </summary>
internal sealed class RecordingReceiptRepository(IReceiptRepository inner) : IReceiptRepository
{
    private readonly List<(ReceiptUserContext User, string[] TransactionIds)> _idLookups = [];
    private readonly List<(ReceiptUserContext User, ReceiptFilterInput? Filter, PageRequest Page)> _pageLookups = [];
    private Exception? _failure;
    private TimeSpan _delay;

    public IReadOnlyList<(ReceiptUserContext User, string[] TransactionIds)> IdLookups => _idLookups;

    public IReadOnlyList<(ReceiptUserContext User, ReceiptFilterInput? Filter, PageRequest Page)> PageLookups => _pageLookups;

    /// <summary>Makes every following lookup throw, to simulate the backing store being unavailable.</summary>
    public void FailWith(Exception failure) => _failure = failure;

    /// <summary>Makes every following page lookup wait (honouring cancellation), to simulate a slow backing store.</summary>
    public void DelayBy(TimeSpan delay) => _delay = delay;

    public ValueTask<IReadOnlyDictionary<string, ReceiptTransaction>> GetByIdsAsync(
        ReceiptUserContext user,
        IReadOnlyList<string> transactionIds,
        CancellationToken cancellationToken)
    {
        if (_failure is not null)
        {
            throw _failure;
        }

        // The DataLoader reuses its key list, so keep a copy.
        lock (_idLookups)
        {
            _idLookups.Add((user, transactionIds.ToArray()));
        }

        return inner.GetByIdsAsync(user, transactionIds, cancellationToken);
    }

    public async ValueTask<Page<ReceiptTransaction>> GetPageAsync(
        ReceiptUserContext user,
        ReceiptFilterInput? filter,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        if (_failure is not null)
        {
            throw _failure;
        }

        lock (_pageLookups)
        {
            _pageLookups.Add((user, filter, page));
        }

        if (_delay > TimeSpan.Zero)
        {
            await Task.Delay(_delay, cancellationToken);
        }

        return await inner.GetPageAsync(user, filter, page, cancellationToken);
    }
}
