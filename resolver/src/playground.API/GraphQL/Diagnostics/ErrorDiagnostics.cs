using System.Diagnostics;
using HotChocolate;
using playground.API.GraphQL.Paging;

namespace playground.API.GraphQL.Diagnostics;

/// <summary>Shared rules for which errors need investigating, and how to correlate them with the logs.</summary>
internal static class ErrorDiagnostics
{
    /// <summary>The GraphQL error extension that carries <see cref="CurrentTraceId"/>.</summary>
    public const string TraceIdExtension = "traceId";

    /// <summary>
    /// The W3C trace id of the current request. ASP.NET Core adds the same id to the scope of every log entry written
    /// while handling the request, so a client can quote it to find the matching logs. Null outside a traced request.
    /// </summary>
    public static string? CurrentTraceId
        => Activity.Current is { } activity && activity.TraceId != default ? activity.TraceId.ToString() : null;

    /// <summary>
    /// True for exceptions that indicate a bug or an outage. Errors the subgraph raises on purpose (authorisation,
    /// pagination) and cancellations (timeouts, disconnected clients) are expected and handled where they occur.
    /// </summary>
    public static bool IsUnexpected(Exception? exception)
        => exception is not null and not (GraphQLException or InvalidPaginationException or OperationCanceledException);
}
