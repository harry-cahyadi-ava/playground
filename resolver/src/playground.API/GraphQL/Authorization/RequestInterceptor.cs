using HotChocolate.AspNetCore;
using HotChocolate.Execution;
using Microsoft.Extensions.Options;

namespace playground.API.GraphQL.Authorization;

/// <summary>
/// Identifies the caller of every GraphQL HTTP request without ever rejecting it. When an <c>Authorization</c> header
/// is sent, its bearer token is validated (including the required roles) and the <see cref="AuthorizationResult"/> is
/// stored in the request's global state under <see cref="AuthorizationResult.GlobalStateKey"/>. Enforcement happens per
/// field: <see cref="RequireAuthorizationTypeInterceptor"/> makes every root field require a successful result, except
/// built-in fields and the receipt queries, which return an <c>UnauthorizedError</c> instead.
/// </summary>
public sealed class RequestInterceptor : DefaultHttpRequestInterceptor
{
    public const string AuthorizationHeader = "Authorization";

    private const string BearerPrefix = "Bearer ";

    private static readonly AuthorizationResult NotBearer = AuthorizationResult.Fail(
        AuthorizationFailure.Unauthenticated,
        $"A Bearer token is required in the {AuthorizationHeader} header.");

    public override async ValueTask OnCreateAsync(
        HttpContext context,
        IRequestExecutor requestExecutor,
        OperationRequestBuilder requestBuilder,
        CancellationToken cancellationToken)
    {
        var header = context.Request.Headers[AuthorizationHeader].ToString();

        // Without a header the caller is anonymous: nothing is stored and the receipt queries ask for a sign-in.
        if (!string.IsNullOrWhiteSpace(header))
        {
            requestBuilder.SetGlobalState(AuthorizationResult.GlobalStateKey, await AuthorizeAsync(context, header, cancellationToken));
        }

        await base.OnCreateAsync(context, requestExecutor, requestBuilder, cancellationToken);
    }

    private static async ValueTask<AuthorizationResult> AuthorizeAsync(HttpContext context, string header, CancellationToken cancellationToken)
    {
        if (!header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase) || header.AsSpan(BearerPrefix.Length).Trim().IsEmpty)
        {
            return NotBearer;
        }

        // Application services come from the request scope because interceptors are built from the schema services.
        var services = context.RequestServices;
        var options = services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        return await services
            .GetRequiredService<IAuthorizationHandler>()
            .ValidateAsync(header[BearerPrefix.Length..].Trim(), options.RequiredRoles, cancellationToken);
    }
}
