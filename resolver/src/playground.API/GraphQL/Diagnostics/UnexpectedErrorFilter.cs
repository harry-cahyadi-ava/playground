using HotChocolate;
using HotChocolate.Execution;
using ReceiptErrorCodes = playground.API.GraphQL.Types.ReceiptErrorCodes;

namespace playground.API.GraphQL.Diagnostics;

/// <summary>
/// Codes unexpected errors as <see cref="ReceiptErrorCodes.UpstreamError"/> and adds the request's trace id, so a
/// reported error can be matched with the server logs. The client only sees HotChocolate's generic
/// "Unexpected Execution Error" message; the exception is logged by <see cref="ExecutionErrorLogger"/>.
/// </summary>
public sealed class UnexpectedErrorFilter : IErrorFilter
{
    public IError OnError(IError error)
    {
        if (!ErrorDiagnostics.IsUnexpected(error.Exception))
        {
            return error;
        }

        var builder = ErrorBuilder.FromError(error).SetCode(ReceiptErrorCodes.UpstreamError);

        if (ErrorDiagnostics.CurrentTraceId is { } traceId)
        {
            builder.SetExtension(ErrorDiagnostics.TraceIdExtension, traceId);
        }

        return builder.Build();
    }
}
