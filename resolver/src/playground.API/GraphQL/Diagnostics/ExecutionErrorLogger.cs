using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Execution.Instrumentation;
using HotChocolate.Resolvers;

namespace playground.API.GraphQL.Diagnostics;

/// <summary>
/// Logs unexpected exceptions anywhere in GraphQL execution. Without it, HotChocolate reports them to the client as
/// "Unexpected Execution Error" and logs nothing. Errors the resolvers already handle (and log) are not repeated.
/// </summary>
public sealed partial class ExecutionErrorLogger(ILogger<ExecutionErrorLogger> logger) : ExecutionDiagnosticEventListener
{
    public override void ResolverError(IMiddlewareContext context, IError error)
    {
        if (ErrorDiagnostics.IsUnexpected(error.Exception))
        {
            LogResolverFailed(error.Exception, context.Path.ToString());
        }
    }

    public override void ResolverError(RequestContext context, ISelection selection, IError error)
    {
        if (ErrorDiagnostics.IsUnexpected(error.Exception))
        {
            LogResolverFailed(error.Exception, selection.ResponseName);
        }
    }

    public override void TaskError(IExecutionTask task, IError error)
    {
        if (ErrorDiagnostics.IsUnexpected(error.Exception))
        {
            LogTaskFailed(error.Exception, error.Message);
        }
    }

    public override void RequestError(RequestContext context, Exception exception)
    {
        if (ErrorDiagnostics.IsUnexpected(exception))
        {
            LogRequestFailed(exception);
        }
    }

    public override void RequestError(RequestContext context, IError error)
    {
        if (ErrorDiagnostics.IsUnexpected(error.Exception))
        {
            LogRequestFailed(error.Exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error while resolving {FieldPath}.")]
    private partial void LogResolverFailed(Exception? exception, string fieldPath);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error in an execution task: {ErrorMessage}")]
    private partial void LogTaskFailed(Exception? exception, string errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error while executing the GraphQL request.")]
    private partial void LogRequestFailed(Exception? exception);
}
