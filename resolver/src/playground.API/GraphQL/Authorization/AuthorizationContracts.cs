namespace playground.API.GraphQL.Authorization;

/// <summary>Why a token was rejected.</summary>
public enum AuthorizationFailure
{
    /// <summary>The token is missing, malformed, expired or otherwise not valid.</summary>
    Unauthenticated,

    /// <summary>The token is valid but the caller lacks a required role.</summary>
    Forbidden,
}

/// <summary>
/// The outcome of validating the <c>Authorization</c> token, stored in the request's global state under
/// <see cref="GlobalStateKey"/> whenever a token was sent. A successful result carries the signed-in user; a failed one
/// carries the reason, which the receipt queries report as an <c>UnauthorizedError</c>.
/// </summary>
public sealed record AuthorizationResult(
    bool Succeeded,
    UserContext? User = null,
    AuthorizationFailure? Failure = null,
    string? Message = null)
{
    /// <summary>The request global-state key under which the result is available to resolvers.</summary>
    public const string GlobalStateKey = nameof(AuthorizationResult);

    public static AuthorizationResult Success(UserContext user) => new(true, user);

    public static AuthorizationResult Fail(AuthorizationFailure failure, string message) => new(false, null, failure, message);
}

/// <summary>The signed-in user, extracted from the <c>Authorization</c> token.</summary>
public sealed record UserContext
{
    /// <summary>The CCP id of the signed-in customer (the JWT <c>sub</c> claim). Receipts are only ever returned for this CCP id.</summary>
    public string? CcpId { get; init; }
}

/// <summary>Validates the <c>Authorization</c> bearer token, checks the caller's roles and extracts the user.</summary>
public interface IAuthorizationHandler
{
    /// <param name="token">The bearer token, without the <c>Bearer </c> prefix.</param>
    /// <param name="requiredRoles">Roles configured under <c>GraphQL:Authorization:RequiredRoles</c>.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    ValueTask<AuthorizationResult> ValidateAsync(string token, IReadOnlyCollection<string> requiredRoles, CancellationToken cancellationToken);
}
