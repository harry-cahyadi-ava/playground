using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Data;
using playground.API.GraphQL.Diagnostics;
using playground.API.GraphQL.Directives;
using playground.API.GraphQL.Loyalty;
using playground.API.GraphQL.Paging;
using playground.API.GraphQL.Scalars;
using playground.API.GraphQL.Types;
using HotChocolate;
using HotChocolate.ApolloFederation;
using HotChocolate.ApolloFederation.Types;
using HotChocolate.Execution.Configuration;
using HotChocolate.Types.Descriptors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using AspNetCoreAuthorizationOptions = Microsoft.AspNetCore.Authorization.AuthorizationOptions;

// Makes the source generator emit AddDigitalReceiptsTypes(), which registers every resolver, type extension and DataLoader.
[assembly: Module("DigitalReceiptsTypes")]

namespace playground.API.GraphQL.Configuration;

public static class ServiceCollectionExtensions
{
    /// <summary>The value of the <c>@namespace</c> schema directive.</summary>
    public const string SchemaNamespace = "Receipt";

    /// <summary>Allows schema introspection when true. Off unless configured (it is on in Development).</summary>
    public const string AllowIntrospectionKey = "GraphQL:AllowIntrospection";

    /// <summary>Registers the receipt data access, options and the GraphQL subgraph.</summary>
    public static IServiceCollection AddDigitalReceiptsSubgraph(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddPaginationOptions(configuration)
            .AddExecutionOptions(configuration)
            .AddJwtAuthentication(configuration)
            .AddLoyaltyValidation(configuration)
            .AddReceiptRepository()
            .AddGraphQLServer()
            // [Authorize] on fields, evaluated against the caller JwtBearer authenticated (HttpContext.User).
            .AddAuthorization()
            .AddSubgraphSchema()
            .AddRequestRules(configuration);

        return services;
    }

    private static IServiceCollection AddExecutionOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<GraphQLExecutionOptions>()
            .Bind(configuration.GetSection(GraphQLExecutionOptions.SectionName))
            .Validate(
                o => o.MaxExecutionDepth > 0,
                $"{GraphQLExecutionOptions.SectionName}:MaxExecutionDepth must be greater than zero.")
            .Validate(
                o => o.ExecutionTimeout > TimeSpan.Zero,
                $"{GraphQLExecutionOptions.SectionName}:ExecutionTimeout must be greater than zero.")
            .ValidateOnStart();

        return services;
    }

    // Options are validated at startup so a bad configuration fails fast instead of on the first request.
    private static IServiceCollection AddPaginationOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<PaginationOptions>()
            .Bind(configuration.GetSection(PaginationOptions.SectionName))
            .Validate(
                o => o.DefaultPageSize > 0 && o.MaxPageSize >= o.DefaultPageSize,
                $"{PaginationOptions.SectionName}:DefaultPageSize must be positive and not exceed MaxPageSize.")
            .ValidateOnStart();

        // Resolvers take the plain options object, which avoids an IOptions lookup on every call.
        return services.AddSingleton(sp => sp.GetRequiredService<IOptions<PaginationOptions>>().Value);
    }

    private static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // The authority and audience must be configured, otherwise no token could ever be accepted.
        services
            .AddOptions<AuthorizationOptions>()
            .Bind(configuration.GetSection(AuthorizationOptions.SectionName))
            .Validate(
                o => Uri.TryCreate(o.Authority, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(o.Audience),
                $"{AuthorizationOptions.SectionName}:Authority must be an absolute URL and Audience must be set.")
            .ValidateOnStart();

        // The subgraph's own scheme, which is not made the default scheme: a host application's authentication (its
        // "Bearer" scheme, default scheme, claim mapping and events) is left as it is. Only /graphql uses this scheme
        // (see MapGraphQLEndpoint). JwtBearer fetches the discovery document and signing keys on first use, caches them
        // and reloads them when a token is signed with an unknown key (key rotation).
        services.AddAuthentication().AddJwtBearer(GraphQLPolicy.AuthenticationScheme);
        services
            .AddOptions<JwtBearerOptions>(GraphQLPolicy.AuthenticationScheme)
            .Configure<IOptions<AuthorizationOptions>>((jwt, options) =>
            {
                var settings = options.Value;

                jwt.Authority = settings.Authority;
                jwt.Audience = settings.Audience;
                jwt.RequireHttpsMetadata = settings.RequireHttpsMetadata;
                // Keep the claim names as issued ("sub", "roles"), instead of mapping them to the long WS-* names. This
                // only affects GraphQL callers, as the scheme is the subgraph's own.
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters.ValidIssuer = string.IsNullOrWhiteSpace(settings.Issuer) ? null : settings.Issuer;
                jwt.TokenValidationParameters.NameClaimType = GraphQLPolicy.SubjectClaim;
                jwt.TokenValidationParameters.RoleClaimType = settings.RoleClaimType;
                jwt.TokenValidationParameters.ClockSkew = TimeSpan.FromMinutes(1);
                jwt.Events = new JwtBearerEvents { OnAuthenticationFailed = AuthenticationFailures.OnAuthenticationFailedAsync };
            });

        services.AddAuthorization();
        services
            .AddOptions<AspNetCoreAuthorizationOptions>()
            .Configure<IOptions<AuthorizationOptions>>((authorization, options)
                => authorization.AddPolicy(GraphQLPolicy.Name, policy => GraphQLPolicy.Configure(policy, options.Value.RequiredRoles)));

        // AuthErrorFilter reads the authentication failure recorded on the HttpContext.
        return services.AddHttpContextAccessor();
    }

    // Validates the loyalty association number supplied in the query input against the caller's CCP id.
    private static IServiceCollection AddLoyaltyValidation(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<LoyaltyOptions>()
            .Bind(configuration.GetSection(LoyaltyOptions.SectionName))
            .Validate(
                o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _),
                $"{LoyaltyOptions.SectionName}:BaseUrl must be an absolute URL.")
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.ValidationUrlPath) && Uri.TryCreate(o.ValidationUrlPath, UriKind.Relative, out _),
                $"{LoyaltyOptions.SectionName}:ValidationUrlPath must be a relative path.")
            .Validate(
                o => o.RequestTimeout > TimeSpan.Zero,
                $"{LoyaltyOptions.SectionName}:RequestTimeout must be greater than zero.")
            .ValidateOnStart();

        services.AddHttpClient<ILoyaltyValidator, LoyaltyServiceClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<LoyaltyOptions>>().Value;
            // A trailing slash keeps the base URL's last segment when the validation path is appended to it.
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
            client.Timeout = options.RequestTimeout;
        });

        // TODO: Remove once the loyalty service is available, so LoyaltyServiceClient (registered above) is used.
        // Registered last, so it replaces the HTTP client as the ILoyaltyValidator.
        services.AddSingleton<ILoyaltyValidator, AlwaysValidLoyaltyValidator>();

        return services;
    }

    // TODO: Replace with the Digital Receipt Service client once it is available.
    private static IServiceCollection AddReceiptRepository(this IServiceCollection services)
        => services.AddSingleton<IReceiptRepository>(new InMemoryReceiptRepository(SimulatedReceiptData.Receipts));

    // What the subgraph exposes: federation, types, scalars, directives and naming.
    private static IRequestExecutorBuilder AddSubgraphSchema(this IRequestExecutorBuilder builder)
        => builder
            // Federation 2.5 matches the @link in the schema (adds @key, @shareable and _service).
            .AddApolloFederation(FederationVersion.Federation25)
            .AddDigitalReceiptsTypes()
            // C# names dictate the schema names (no naming attributes).
            .AddConvention<INamingConventions, SubgraphNamingConventions>()
            // Types that are only reachable through unions, so they are registered explicitly.
            .AddType<ReceiptTransactionItemProduct>()
            .AddType<ReceiptTransactionItemBag>()
            .AddSubgraphScalars()
            .AddDirectiveType<MetadataDirectiveType>()
            .AddDirectiveType<NamespaceDirectiveType>()
            .TryAddTypeInterceptor<NamespaceDirectiveTypeInterceptor>()
            // HotChocolate's authorization adds this enum for its internal @authorize directive. It is published in the
            // SDL, so it is hidden from the supergraph's API schema.
            .AddTypeExtension(new EnumTypeExtension(d => d.Name("ApplyPolicy").Inaccessible()));

    private static IRequestExecutorBuilder AddSubgraphScalars(this IRequestExecutorBuilder builder)
        => builder
            .AddType<MoneyType>()
            .AddType<FlybuysBarcodeNumberType>()
            .AddType<FlybuysMemberNumberType>()
            // Every decimal in the schema is a monetary amount.
            .BindRuntimeType<decimal, MoneyType>()
            .BindRuntimeType<FlybuysBarcodeNumber, FlybuysBarcodeNumberType>()
            .BindRuntimeType<FlybuysMemberNumber, FlybuysMemberNumberType>();

    // How requests are handled: errors, authorisation, introspection and limits.
    private static IRequestExecutorBuilder AddRequestRules(this IRequestExecutorBuilder builder, IConfiguration configuration)
        => builder
            .AddErrorFilter<PaginationErrorFilter>()
            .AddErrorFilter(services => new AuthErrorFilter(GetApplicationService<IHttpContextAccessor>(services)))
            // Logs unexpected execution errors and tags them with UPSTREAM_ERROR and the trace id of the log entries.
            .AddDiagnosticEventListener(services => new ExecutionErrorLogger(GetApplicationService<ILogger<ExecutionErrorLogger>>(services)))
            .AddErrorFilter<UnexpectedErrorFilter>()
            // Schema introspection (__schema, __type) is only for development tools; _service { sdl } stays available
            // for supergraph composition.
            .DisableIntrospection(!configuration.GetValue<bool>(AllowIntrospectionKey))
            // Reject abusively deep operations before they are executed.
            .ConfigureValidation((services, validation) =>
                validation.AddMaxExecutionDepthRule(GetExecutionOptions(services).MaxExecutionDepth))
            // Keep the SDL free of @cost annotations; the subgraph contract is defined by schema.graphql.
            .ModifyCostOptions(o => o.ApplyCostDefaults = false)
            .ModifyRequestOptions((services, o) => o.ExecutionTimeout = GetExecutionOptions(services).ExecutionTimeout);

    private static GraphQLExecutionOptions GetExecutionOptions(IServiceProvider services)
        => GetApplicationService<IOptions<GraphQLExecutionOptions>>(services).Value;

    // Application services (options, logging) are registered on the application container. Depending on the callback,
    // HotChocolate hands over either that or its schema services, which reach it through IRootServiceProviderAccessor.
    private static T GetApplicationService<T>(IServiceProvider services)
        where T : notnull
        => (services.GetService<IRootServiceProviderAccessor>()?.ServiceProvider ?? services).GetRequiredService<T>();
}
