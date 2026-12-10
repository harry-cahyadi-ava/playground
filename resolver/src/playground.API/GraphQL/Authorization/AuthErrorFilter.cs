using HotChocolate;
using HotChocolate.Execution;
using playground.API.GraphQL.Diagnostics;
using ReceiptErrorCodes = playground.API.GraphQL.Types.ReceiptErrorCodes;

namespace playground.API.GraphQL.Authorization;

/// <summary>
/// Replaces HotChocolate's single "not authenticated" error (raised by <c>[Authorize]</c> and the entity resolver)
/// with one that says why: no token was sent, the token expired, the token is not valid, or it could not be checked.
/// The reason a token is invalid is only logged (by JwtBearer), never returned.
/// </summary>
public sealed class AuthErrorFilter(IHttpContextAccessor httpContextAccessor) : IErrorFilter
{
    public const string AuthRequiredMessage = "Authentication is required. Send a bearer token in the Authorization header.";
    public const string TokenExpiredMessage = "The access token has expired.";
    public const string TokenInvalidMessage = "The access token is not valid.";
    public const string AuthorityUnavailableMessage = "The access token cannot be validated at the moment. Please try again later.";

    public IError OnError(IError error)
    {
        if (error.Code != ErrorCodes.Authentication.NotAuthenticated)
        {
            return error;
        }

        var builder = ErrorBuilder.FromError(error);

        switch (AuthenticationFailures.Get(httpContextAccessor.HttpContext))
        {
            case AuthenticationFailure.TokenExpired:
                builder.SetCode(ReceiptErrorCodes.AuthTokenExpired).SetMessage(TokenExpiredMessage);
                break;
            case AuthenticationFailure.TokenInvalid:
                builder.SetCode(ReceiptErrorCodes.AuthTokenInvalid).SetMessage(TokenInvalidMessage);
                break;
            case AuthenticationFailure.AuthorityUnavailable:
                builder.SetCode(ReceiptErrorCodes.UpstreamError).SetMessage(AuthorityUnavailableMessage);

                if (ErrorDiagnostics.CurrentTraceId is { } traceId)
                {
                    builder.SetExtension(ErrorDiagnostics.TraceIdExtension, traceId);
                }

                break;
            default:
                builder.SetCode(ReceiptErrorCodes.AuthRequired).SetMessage(AuthRequiredMessage);
                break;
        }

        return builder.Build();
    }
}
