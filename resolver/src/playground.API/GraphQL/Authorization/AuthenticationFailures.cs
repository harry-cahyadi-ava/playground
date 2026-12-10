using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace playground.API.GraphQL.Authorization;

/// <summary>Why the bearer token of a request did not authenticate the caller.</summary>
public enum AuthenticationFailure
{
    /// <summary>The token has expired.</summary>
    TokenExpired,

    /// <summary>The token is malformed, wrongly signed, or for another issuer or audience.</summary>
    TokenInvalid,

    /// <summary>The token could not be checked because the authority's discovery document or keys are unavailable.</summary>
    AuthorityUnavailable,
}

/// <summary>
/// Records why JWT bearer authentication failed, so <see cref="AuthErrorFilter"/> can tell the caller. A rejected
/// token leaves the request anonymous (it is not rejected at the HTTP level), so fields that need no caller still work.
/// </summary>
public static class AuthenticationFailures
{
    private static readonly object ItemKey = new();

    /// <summary>The <see cref="JwtBearerEvents.OnAuthenticationFailed"/> handler.</summary>
    public static async Task OnAuthenticationFailedAsync(AuthenticationFailedContext context)
    {
        context.HttpContext.Items[ItemKey] = await ClassifyAsync(context);

        // Without a result, JwtBearer rethrows exceptions that are not token validation failures (e.g. the authority
        // being unreachable), which would fail the whole request instead of leaving the caller anonymous.
        context.Fail(context.Exception);
    }

    /// <summary>Why authentication failed for the request, or null when no token was sent (or it was valid).</summary>
    public static AuthenticationFailure? Get(HttpContext? httpContext)
        => httpContext?.Items.TryGetValue(ItemKey, out var failure) == true ? (AuthenticationFailure)failure! : null;

    private static async Task<AuthenticationFailure> ClassifyAsync(AuthenticationFailedContext context)
    {
        switch (context.Exception)
        {
            case SecurityTokenExpiredException:
                return AuthenticationFailure.TokenExpired;

            // Malformed tokens surface as ArgumentExceptions (SecurityTokenMalformedException).
            case SecurityTokenException or ArgumentException:
                // A missing signing key or issuer is also what an unreachable authority looks like, because the token
                // handler swallows the error fetching the discovery document. Asking for it again tells the two apart;
                // once fetched, the document is cached, so this costs nothing for genuinely invalid tokens.
                return await IsAuthorityReachableAsync(context) ? AuthenticationFailure.TokenInvalid : AuthenticationFailure.AuthorityUnavailable;

            // Thrown by JwtBearer itself while preparing to validate, e.g. the discovery document could not be fetched.
            default:
                return AuthenticationFailure.AuthorityUnavailable;
        }
    }

    private static async Task<bool> IsAuthorityReachableAsync(AuthenticationFailedContext context)
    {
        if (context.Options.ConfigurationManager is not { } configurationManager)
        {
            return true;
        }

        try
        {
            await configurationManager.GetConfigurationAsync(context.HttpContext.RequestAborted);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }
}
