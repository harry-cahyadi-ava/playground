namespace playground.API.GraphQL.Configuration;

/// <summary>Limits applied to every GraphQL operation. Validated at startup.</summary>
public sealed class GraphQLExecutionOptions
{
    public const string SectionName = "GraphQL:Execution";

    /// <summary>The deepest field nesting an operation may have; deeper operations are rejected before execution. Must be positive.</summary>
    public int MaxExecutionDepth { get; set; } = 15;

    /// <summary>How long an operation may run before it is cancelled. Must be positive.</summary>
    public TimeSpan ExecutionTimeout { get; set; } = TimeSpan.FromSeconds(30);
}
