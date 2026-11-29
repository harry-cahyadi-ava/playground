using playground.API.GraphQL;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDigitalReceiptsSubgraph(builder.Configuration);
builder.Services.AddHealthChecks();

var app = builder.Build();

// GraphQL endpoint (default route: /graphql).
app.MapGraphQL();
app.MapHealthChecks("/health");

app.Run();

// Exposes the entry point to integration tests.
public partial class Program;
