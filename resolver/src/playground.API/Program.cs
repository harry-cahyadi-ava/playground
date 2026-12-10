using playground.API.GraphQL.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDigitalReceiptsSubgraph(builder.Configuration);
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
// Applies the /graphql endpoint policy, which authenticates GraphQL callers with the subgraph's own scheme. A missing
// or rejected token leaves the request anonymous, and [Authorize] on the GraphQL fields decides what it may see.
app.UseAuthorization();

// GraphQL endpoint (default route: /graphql).
app.MapGraphQLEndpoint();
app.MapHealthChecks("/health");

app.Run();

// Exposes the entry point to integration tests.
public partial class Program;
