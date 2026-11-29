using playground.API.GraphQL.Types;
using HotChocolate;
using HotChocolate.Configuration;
using HotChocolate.Language;
using HotChocolate.Resolvers;
using HotChocolate.Types.Descriptors.Configurations;

namespace playground.API.GraphQL.Authorization;

/// <summary>
/// Makes authorisation the default for every root field, so a new query can never be exposed by accident.
/// <list type="bullet">
/// <item>Built-in fields (<c>__typename</c>, introspection, <c>_service</c>, ...) are left open.</item>
/// <item>Fields whose result can be an <see cref="UnauthorizedError"/> (<c>receipt</c>, <c>receipts</c>) check the
/// caller themselves and report a failure inside the result, as the schema defines.</item>
/// <item>Every other root field requires a successful <see cref="AuthorizationResult"/>; otherwise it resolves to null
/// with an <c>UNAUTHENTICATED</c> or <c>FORBIDDEN</c> error.</item>
/// </list>
/// </summary>
public sealed class RequireAuthorizationTypeInterceptor : TypeInterceptor
{
    public const string UnauthenticatedCode = "UNAUTHENTICATED";
    public const string ForbiddenCode = "FORBIDDEN";

    private const string MiddlewareKey = "DigitalReceipts.RequireAuthorization";
    private const string SignInRequiredMessage = "A signed-in caller is required for this field.";

    private static readonly FieldMiddleware RequireAuthorization = next => async context =>
    {
        var authorization = context.GetGlobalStateOrDefault<AuthorizationResult>(AuthorizationResult.GlobalStateKey);

        if (authorization is not { Succeeded: true })
        {
            throw Reject(authorization);
        }

        await next(context);
    };

    private readonly List<ObjectTypeConfiguration> _rootTypes = [];

    // Root types are known here, but their fields are only complete once type extensions (every [QueryType] class)
    // have been merged in, so the guard is applied in OnAfterMergeTypeExtensions.
    public override void OnAfterResolveRootType(
        ITypeCompletionContext completionContext,
        ObjectTypeConfiguration configuration,
        OperationType operationType)
        => _rootTypes.Add(configuration);

    public override void OnAfterMergeTypeExtensions()
    {
        foreach (var field in _rootTypes.SelectMany(type => type.Fields))
        {
            if (!IsBuiltIn(field) && !ReportsUnauthorizedInResult(field.ResultType))
            {
                // Runs first, before the resolver and any other middleware of the field.
                field.MiddlewareConfigurations.Insert(0, new FieldMiddlewareConfiguration(RequireAuthorization, isRepeatable: false, key: MiddlewareKey));
            }
        }

        _rootTypes.Clear();
    }

    // Introspection (__schema, __type, __typename) and federation (_service, _entities) fields need no caller.
    private static bool IsBuiltIn(ObjectFieldConfiguration field)
        => field.IsIntrospectionField || field.Name.StartsWith('_');

    internal static bool ReportsUnauthorizedInResult(Type? resultType)
    {
        if (resultType is { IsGenericType: true } && resultType.GetGenericTypeDefinition() is var definition
            && (definition == typeof(Task<>) || definition == typeof(ValueTask<>)))
        {
            resultType = resultType.GetGenericArguments()[0];
        }

        return resultType is not null && resultType != typeof(object) && resultType.IsAssignableFrom(typeof(UnauthorizedError));
    }

    private static GraphQLException Reject(AuthorizationResult? authorization)
    {
        var forbidden = authorization?.Failure == AuthorizationFailure.Forbidden;

        return new GraphQLException(
            ErrorBuilder.New()
                .SetMessage(authorization?.Message ?? SignInRequiredMessage)
                .SetCode(forbidden ? ForbiddenCode : UnauthenticatedCode)
                .Build());
    }
}
