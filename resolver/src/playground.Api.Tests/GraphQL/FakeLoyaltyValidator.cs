using System.Collections.Concurrent;
using playground.API.GraphQL.Loyalty;

namespace playground.Api.Tests.GraphQL;

/// <summary>Accepts only the loyalty association numbers registered with <see cref="Accept"/>, and records every call.</summary>
internal sealed class FakeLoyaltyValidator : ILoyaltyValidator
{
    private readonly ConcurrentDictionary<(string CcpId, string Code), bool> _accepted = new();
    private readonly ConcurrentQueue<(string CcpId, string Code)> _calls = new();

    public IReadOnlyList<(string CcpId, string Code)> Calls => [.. _calls];

    /// <summary>Makes <paramref name="code"/> valid for <paramref name="ccpId"/>.</summary>
    public void Accept(string ccpId, string code) => _accepted[(ccpId, code)] = true;

    public Task<bool> IsValidAsync(string ccpId, string loyaltyAssociationCode, CancellationToken cancellationToken)
    {
        _calls.Enqueue((ccpId, loyaltyAssociationCode));
        return Task.FromResult(_accepted.ContainsKey((ccpId, loyaltyAssociationCode)));
    }
}
