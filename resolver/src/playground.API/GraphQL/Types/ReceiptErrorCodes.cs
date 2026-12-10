using HotChocolate;

namespace playground.API.GraphQL.Types;

/// <summary>
/// The machine-readable error codes of this subgraph: the <c>extensions.code</c> of errors in the root
/// <c>errors</c> array.
/// </summary>
public static class ReceiptErrorCodes
{
    /// <summary>The field requires a signed-in caller, but no bearer token was sent.</summary>
    public const string AuthRequired = "AUTH_REQUIRED";

    /// <summary>The bearer token has expired.</summary>
    public const string AuthTokenExpired = "AUTH_TOKEN_EXPIRED";

    /// <summary>The bearer token is not valid: malformed, wrongly signed, or for another issuer or audience.</summary>
    public const string AuthTokenInvalid = "AUTH_TOKEN_INVALID";

    /// <summary>
    /// The token is valid, but the caller does not satisfy the policy (a required role or the <c>sub</c> claim is
    /// missing). HotChocolate's own code, kept as is.
    /// </summary>
    public const string NotAuthorized = ErrorCodes.Authentication.NotAuthorized;

    /// <summary>
    /// An unexpected failure, such as the data source or the identity provider being unavailable, or a bug. The
    /// details are only logged; the error carries a <c>traceId</c> to find them.
    /// </summary>
    public const string UpstreamError = "UPSTREAM_ERROR";
}
