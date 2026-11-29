using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Data;
using playground.API.GraphQL.DataLoaders;
using playground.API.GraphQL.Diagnostics;
using playground.API.GraphQL.Paging;
using HotChocolate;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>
/// The root queries, and the only fields that require authorisation. Both are scoped to the customer of the request's
/// successful <see cref="AuthorizationResult"/> (see <see cref="RequestInterceptor"/>) and otherwise return an
/// <see cref="UnauthorizedError"/>. A receipt that belongs to anyone else is reported exactly like one that does not exist.
/// </summary>
[QueryType]
public static partial class ReceiptQueries
{
    private const string LoggerCategory = "playground.API.GraphQL.Types.ReceiptQueries";

    /// <summary>Get the receipt for the given ID.</summary>
    public static async Task<IReceiptResponse> GetReceiptAsync(
        ReceiptInput input,
        [GlobalState(AuthorizationResult.GlobalStateKey)] AuthorizationResult? authorization,
        IReceiptByIdDataLoader receiptById,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (ReceiptUserContext.For(authorization, input.LoyaltyAssociationCode) is not { } user)
        {
            return UnauthorizedError.For(authorization);
        }

        try
        {
            return await receiptById.LoadAsync(new ReceiptByIdKey(user, input.TransactionId), cancellationToken)
                ?? (IReceiptResponse)NotFoundError.ForReceipt(input.TransactionId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Log.ReceiptLoadCancelled(loggerFactory.CreateLogger(LoggerCategory), input.TransactionId);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.ReceiptLoadFailed(loggerFactory.CreateLogger(LoggerCategory), exception, input.TransactionId);
            return InternalServerError.WithReference(ErrorDiagnostics.CurrentTraceId);
        }
    }

    /// <summary>Get a paginated list of receipts matching the given input.</summary>
    public static async Task<IReceiptsResponse> GetReceiptsAsync(
        ReceiptsInput? input,
        [GlobalState(AuthorizationResult.GlobalStateKey)] AuthorizationResult? authorization,
        IReceiptRepository repository,
        [Service] PaginationOptions paginationOptions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (ReceiptUserContext.For(authorization, input?.LoyaltyAssociationCode) is not { } user)
        {
            return UnauthorizedError.For(authorization);
        }

        // Validated before the repository is called: invalid arguments are the client's mistake, are never sent to
        // the data source, and surface as a coded error through PaginationErrorFilter.
        var page = PageRequest.From(input?.Pagination, paginationOptions);

        try
        {
            return ReceiptTransactionConnection.From(await repository.GetPageAsync(user, input?.Filter, page, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Log.ReceiptsLoadCancelled(loggerFactory.CreateLogger(LoggerCategory), user.CcpId);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.ReceiptsLoadFailed(loggerFactory.CreateLogger(LoggerCategory), exception, user.CcpId);
            return InternalServerError.WithReference(ErrorDiagnostics.CurrentTraceId);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Error, Message = "Failed to load receipt {TransactionId}.")]
        public static partial void ReceiptLoadFailed(ILogger logger, Exception exception, string transactionId);

        [LoggerMessage(Level = LogLevel.Error, Message = "Failed to load receipts for CCP id {CcpId}.")]
        public static partial void ReceiptsLoadFailed(ILogger logger, Exception exception, string ccpId);

        // A cancellation is the request timing out (GraphQL:Execution:ExecutionTimeout) or the client disconnecting.
        [LoggerMessage(Level = LogLevel.Warning, Message = "Loading receipt {TransactionId} was cancelled (timed out or the client disconnected).")]
        public static partial void ReceiptLoadCancelled(ILogger logger, string transactionId);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Loading receipts for CCP id {CcpId} was cancelled (timed out or the client disconnected).")]
        public static partial void ReceiptsLoadCancelled(ILogger logger, string ccpId);
    }
}
