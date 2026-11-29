using HotChocolate;
using HotChocolate.Execution;

namespace playground.API.GraphQL.Diagnostics;

/// <summary>
/// Adds the request's trace id to unexpected errors (the client sees only "Unexpected Execution Error"), so a reported
/// error can be matched with the server logs.
/// </summary>
public sealed class TraceIdErrorFilter : IErrorFilter
{
    public IError OnError(IError error)
        => ErrorDiagnostics.IsUnexpected(error.Exception) && ErrorDiagnostics.CurrentTraceId is { } traceId
            ? ErrorBuilder.FromError(error).SetExtension(ErrorDiagnostics.TraceIdExtension, traceId).Build()
            : error;
}
