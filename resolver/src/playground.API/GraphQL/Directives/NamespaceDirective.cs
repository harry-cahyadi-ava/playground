using HotChocolate.Configuration;
using HotChocolate.Types;
using HotChocolate.Types.Descriptors;
using HotChocolate.Types.Descriptors.Configurations;
using playground.API.GraphQL.Configuration;

namespace playground.API.GraphQL.Directives;

/// <summary>Runtime value of the <c>@namespace(name)</c> schema directive.</summary>
public sealed record NamespaceDirective(string Name);

/// <summary>Declares <c>directive @namespace(name: String!) on SCHEMA</c>.</summary>
public sealed class NamespaceDirectiveType : DirectiveType<NamespaceDirective>
{
    protected override void Configure(IDirectiveTypeDescriptor<NamespaceDirective> descriptor)
    {
        descriptor.Name("namespace");
        descriptor.Description("Declares the namespace of the subgraph.");
        descriptor.Location(DirectiveLocation.Schema);
        descriptor.Argument(d => d.Name).Type<NonNullType<StringType>>();
    }
}

/// <summary>
/// Puts <c>@namespace(name: "Receipt")</c> on the schema definition. A type interceptor rather than
/// <c>ConfigureSchema(b => b.SetSchema(...))</c>, because HotChocolate's authorization calls <c>SetSchema</c> itself
/// while the schema is created, which replaces any earlier <c>SetSchema</c> configuration.
/// </summary>
public sealed class NamespaceDirectiveTypeInterceptor : TypeInterceptor
{
    public override void OnBeforeRegisterDependencies(ITypeDiscoveryContext discoveryContext, TypeSystemConfiguration configuration)
    {
        if (configuration is SchemaTypeConfiguration schema)
        {
            SchemaTypeDescriptor
                .From(discoveryContext.DescriptorContext, schema)
                .Directive(new NamespaceDirective(ServiceCollectionExtensions.SchemaNamespace));
        }
    }
}
