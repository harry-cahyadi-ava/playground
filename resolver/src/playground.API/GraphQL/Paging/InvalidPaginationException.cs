namespace playground.API.GraphQL.Paging;

/// <summary>Raised when the client supplies pagination arguments that cannot be honoured.</summary>
public sealed class InvalidPaginationException(string message) : Exception(message);
