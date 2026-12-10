using HotChocolate.Language;

namespace playground.Api.Tests.GraphQL;

/// <summary>
/// Verifies that the subgraph built from the C# types honours the contract in <c>schema.graphql</c>: every type,
/// field, argument, nullability, interface, enum value, union member and contract directive must match, and the
/// subgraph must not expose anything that the contract does not declare (apart from the federation plumbing).
/// </summary>
public sealed class SchemaContractTests
{
    // Added by Apollo Federation, the built-in scalars and HotChocolate's authorization (ApplyPolicy, @inaccessible);
    // not part of the contract file.
    private static readonly HashSet<string> FederationTypes = ["_Service", "_Any", "_Entity", "FieldSet", "link__Import", "link__Purpose", "ApplyPolicy"];

    // The only root fields open to anonymous callers: federation plumbing the router calls without a user token
    // (_entities checks the GraphQL policy in the reference resolver), and introspection, whose names start with "__".
    private static readonly HashSet<string> OpenRootFields = ["_service", "_entities"];

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenSchemaIsBuilt_RequiresAuthorizationOnEveryRootFieldExceptTheOpenOnes()
    {
        await using var harness = await SubgraphHarness.CreateAsync();
        var schema = harness.Executor.Schema;

        var fields = new[] { schema.QueryType, schema.MutationType, schema.SubscriptionType }
            .Where(type => type is not null)
            .SelectMany(type => type!.Fields)
            .Where(field => !OpenRootFields.Contains(field.Name) && !field.Name.StartsWith("__", StringComparison.Ordinal))
            .ToList();

        Assert.Contains(fields, field => field.Name == "receipts");
        Assert.Empty(fields.Where(field => !field.Directives.ContainsName("authorize")).Select(field => field.Name));
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenSchemaIsBuilt_MatchesEveryContractType()
    {
        var contract = LoadContractTypes();
        var actual = await LoadActualTypesAsync();

        Assert.True(contract.Count > 30, "The contract file looks incomplete.");

        foreach (var (name, expected) in contract)
        {
            Assert.True(actual.TryGetValue(name, out var found), $"Type '{name}' is missing from the subgraph.");
            Assert.Equal(Describe(expected), Describe(found));
        }
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenSchemaIsBuilt_ExposesNothingBeyondContract()
    {
        var contract = LoadContractTypes();
        var actual = await LoadActualTypesAsync();

        var extra = actual.Keys.Where(name => !contract.ContainsKey(name) && !FederationTypes.Contains(name));

        Assert.Empty(extra);
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenSdlIsRequested_LinksFederation25AndDeclaresNamespace()
    {
        var sdl = await LoadSdlAsync();

        Assert.Contains("https://specs.apollo.dev/federation/v2.5", sdl);
        Assert.Contains("@namespace(name: \"Receipt\")", sdl);
        Assert.DoesNotContain("@cost", sdl);
        Assert.Matches(@"enum ApplyPolicy\s+@inaccessible", sdl);
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenIntrospectionIsNotConfigured_RejectsSchemaIntrospection()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        using var result = await harness.ExecuteAsync("{ __schema { queryType { name } } }");

        Assert.True(result.RootElement.TryGetProperty("errors", out var errors));
        Assert.NotEmpty(errors.EnumerateArray());
    }

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenIntrospectionIsAllowed_AcceptsAFullIntrospectionQuery()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [ServiceCollectionExtensions.AllowIntrospectionKey] = "true" });

        // The query development tools (GraphiQL, Nitro, Postman) send; its TypeRef fragment nests ofType 8 levels deep.
        var data = await harness.QueryAsync(FullIntrospectionQuery);

        Assert.True(data.GetProperty("__schema").GetProperty("types").GetArrayLength() > 30);
    }

    private const string FullIntrospectionQuery = """
        query IntrospectionQuery {
          __schema {
            queryType { name }
            mutationType { name }
            subscriptionType { name }
            types { ...FullType }
            directives { name description locations args { ...InputValue } }
          }
        }
        fragment FullType on __Type {
          kind name description
          fields(includeDeprecated: true) { name description args { ...InputValue } type { ...TypeRef } isDeprecated deprecationReason }
          inputFields { ...InputValue }
          interfaces { ...TypeRef }
          enumValues(includeDeprecated: true) { name description isDeprecated deprecationReason }
          possibleTypes { ...TypeRef }
        }
        fragment InputValue on __InputValue { name description type { ...TypeRef } defaultValue }
        fragment TypeRef on __Type {
          kind name
          ofType { kind name ofType { kind name ofType { kind name ofType { kind name ofType { kind name ofType { kind name ofType { kind name } } } } } } }
        }
        """;

    [Fact]
    public async Task AddDigitalReceiptsSubgraph_WhenIntrospectionIsAllowed_ReturnsTheSchema()
    {
        await using var harness = await SubgraphHarness.CreateAsync(
            settings: new Dictionary<string, string?> { [ServiceCollectionExtensions.AllowIntrospectionKey] = "true" });

        var data = await harness.QueryAsync("{ __schema { queryType { name } } }");

        Assert.Equal("Query", data.GetProperty("__schema").GetProperty("queryType").GetProperty("name").GetString());
    }

    private static Dictionary<string, ITypeDefinitionNode> LoadContractTypes()
        => ToTypes(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.graphql")));

    private async Task<Dictionary<string, ITypeDefinitionNode>> LoadActualTypesAsync()
        => ToTypes(await LoadSdlAsync());

    private async Task<string> LoadSdlAsync()
    {
        await using var harness = await SubgraphHarness.CreateAsync();

        var data = await harness.QueryAsync("{ _service { sdl } }", ccpId: null);
        return data.GetProperty("_service").GetProperty("sdl").GetString()!;
    }

    private static Dictionary<string, ITypeDefinitionNode> ToTypes(string sdl)
        => Utf8GraphQLParser.Parse(sdl).Definitions.OfType<ITypeDefinitionNode>().ToDictionary(d => d.Name.Value);

    // Reduces a definition to the facts that make up the contract, so two definitions compare as plain text.
    private static string Describe(ITypeDefinitionNode node)
    {
        var lines = new List<string>();

        switch (node)
        {
            case ObjectTypeDefinitionNode obj:
                lines.Add($"type {obj.Name.Value} implements {string.Join(",", obj.Interfaces.Select(i => i.Name.Value).Order())} {Directives(obj.Directives)}");
                // Federation adds _service (and _entities) to Query.
                lines.AddRange(obj.Fields.Where(f => !f.Name.Value.StartsWith('_')).Select(Field).Order());
                break;
            case InterfaceTypeDefinitionNode iface:
                lines.Add($"interface {iface.Name.Value}");
                lines.AddRange(iface.Fields.Select(Field).Order());
                break;
            case InputObjectTypeDefinitionNode input:
                lines.Add($"input {input.Name.Value}");
                lines.AddRange(input.Fields.Select(f => $"{f.Name.Value}: {f.Type}").Order());
                break;
            case EnumTypeDefinitionNode enumType:
                lines.Add($"enum {enumType.Name.Value}");
                lines.AddRange(enumType.Values.Select(v => $"{v.Name.Value} {Directives(v.Directives)}").Order());
                break;
            case UnionTypeDefinitionNode union:
                lines.Add($"union {union.Name.Value} = {string.Join("|", union.Types.Select(t => t.Name.Value).Order())}");
                break;
            default:
                lines.Add($"{node.Kind} {node.Name.Value}");
                break;
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string Field(FieldDefinitionNode field)
        => $"{field.Name.Value}({string.Join(", ", field.Arguments.Select(a => $"{a.Name.Value}: {a.Type}"))}): {field.Type}";

    // Only directives that are part of the contract (federation and @metadata) are compared, in a stable order.
    private static string Directives(IReadOnlyList<DirectiveNode> directives)
        => string.Join(" ", directives
            .Where(d => d.Name.Value is "key" or "shareable" or "metadata")
            .Select(d => $"@{d.Name.Value}({string.Join(",", d.Arguments.Select(a => $"{a.Name.Value}={a.Value.Value}"))})")
            .Order());
}
