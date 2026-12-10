using System.Security.Claims;
using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Data;
using playground.API.GraphQL.DataLoaders;
using playground.API.GraphQL.Loyalty;
using playground.API.GraphQL.Paging;
using HotChocolate;
using HotChocolate.Authorization;
using HotChocolate.Types;

namespace playground.API.GraphQL.Types;

/// <summary>
/// The root queries. Both require the <see cref="GraphQLPolicy"/> and are scoped to the signed-in customer: a receipt
/// that belongs to anyone else is reported exactly like one that does not exist. Authorisation failures and unexpected
/// errors are reported in the root <c>errors</c> array (see <see cref="AuthErrorFilter"/> and
/// <see cref="Diagnostics.UnexpectedErrorFilter"/>).
/// </summary>
[QueryType]
public static partial class ReceiptQueries
{
    private const string LoggerCategory = "playground.API.GraphQL.Types.ReceiptQueries";

    /// <summary>Get the receipt for the given ID.</summary>
    /// <returns>The receipt, or null when it does not exist or belongs to someone else.</returns>
    [Authorize(Policy = GraphQLPolicy.Name)]
    public static async Task<ReceiptTransaction?> GetReceiptAsync(
        ReceiptInput input,
        ClaimsPrincipal claimsPrincipal,
        IReceiptByIdDataLoader receiptById,
        ILoyaltyValidator loyaltyValidator,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var user = await ReceiptUserContext.ForAsync(claimsPrincipal, input.LoyaltyAssociationCode, loyaltyValidator, cancellationToken);

        try
        {
            return await receiptById.LoadAsync(new ReceiptByIdKey(user, input.TransactionId), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Log.ReceiptLoadCancelled(loggerFactory.CreateLogger(LoggerCategory), input.TransactionId);
            throw;
        }
    }

    /// <summary>Get a paginated list of receipts matching the given input.</summary>
    [Authorize(Policy = GraphQLPolicy.Name)]
    public static async Task<ReceiptTransactionConnection> GetReceiptsAsync(
        ReceiptsInput? input,
        ClaimsPrincipal claimsPrincipal,
        IReceiptRepository repository,
        [Service] PaginationOptions paginationOptions,
        ILoyaltyValidator loyaltyValidator,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var user = await ReceiptUserContext.ForAsync(claimsPrincipal, input?.LoyaltyAssociationCode, loyaltyValidator, cancellationToken);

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
    }

    // Other failures are logged by ExecutionErrorLogger and reported as UPSTREAM_ERROR.
    private static partial class Log
    {
        // A cancellation is the request timing out (GraphQL:Execution:ExecutionTimeout) or the client disconnecting.
        [LoggerMessage(Level = LogLevel.Warning, Message = "Loading receipt {TransactionId} was cancelled (timed out or the client disconnected).")]
        public static partial void ReceiptLoadCancelled(ILogger logger, string transactionId);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Loading receipts for CCP id {CcpId} was cancelled (timed out or the client disconnected).")]
        public static partial void ReceiptsLoadCancelled(ILogger logger, string ccpId);
    }
}
