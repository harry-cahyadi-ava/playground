using playground.API.GraphQL.Authorization;
using playground.API.GraphQL.Data;
using playground.API.GraphQL.Diagnostics;
using playground.API.GraphQL.Directives;
using playground.API.GraphQL.Paging;
using playground.API.GraphQL.Scalars;
using playground.API.GraphQL.Types;
using HotChocolate;
using HotChocolate.ApolloFederation;
using HotChocolate.Execution.Configuration;
using HotChocolate.Types.Descriptors;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

// Makes the source generator emit AddDigitalReceiptsTypes(), which registers every resolver, type extension and DataLoader.
[assembly: Module("DigitalReceiptsTypes")]

namespace playground.API.GraphQL;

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
            .AddTokenValidation(configuration)
            .AddReceiptRepository()
            .AddGraphQLServer()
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

    private static IServiceCollection AddTokenValidation(this IServiceCollection services, IConfiguration configuration)
    {
        // The authority and audience must be configured, otherwise every receipt query would be unauthorised.
        services
            .AddOptions<AuthorizationOptions>()
            .Bind(configuration.GetSection(AuthorizationOptions.SectionName))
            .Validate(
                o => Uri.TryCreate(o.Authority, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(o.Audience),
                $"{AuthorizationOptions.SectionName}:Authority must be an absolute URL and Audience must be set.")
            .ValidateOnStart();

        // The discovery document and signing keys are fetched on first use, then cached and refreshed by the manager.
        services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(sp =>
        {
            var authorization = sp.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

            return new ConfigurationManager<OpenIdConnectConfiguration>(
                $"{authorization.Authority.TrimEnd('/')}/.well-known/openid-configuration",
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever { RequireHttps = authorization.RequireHttpsMetadata });
        });

        return services.AddSingleton<IAuthorizationHandler, AuthorizationHandler>();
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
            .AddType<ReceiptTransaction>()
            .AddType<ReceiptTransactionConnection>()
            .AddType<ReceiptTransactionItemProduct>()
            .AddType<ReceiptTransactionItemBag>()
            .AddType<NotFoundError>()
            .AddType<UnauthorizedError>()
            .AddType<InternalServerError>()
            .AddSubgraphScalars()
            .AddDirectiveType<MetadataDirectiveType>()
            .AddDirectiveType<NamespaceDirectiveType>()
            .ConfigureSchema(schema => schema.SetSchema(d => d.Directive(new NamespaceDirective(SchemaNamespace))));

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
            // Logs unexpected execution errors and tags them with the trace id that is also on the log entries.
            .AddDiagnosticEventListener(services => new ExecutionErrorLogger(GetApplicationService<ILogger<ExecutionErrorLogger>>(services)))
            .AddErrorFilter<TraceIdErrorFilter>()
            // Identifies the caller of every request; RequireAuthorizationTypeInterceptor makes root fields require one.
            .AddHttpRequestInterceptor<RequestInterceptor>()
            .TryAddTypeInterceptor(typeof(RequireAuthorizationTypeInterceptor))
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
