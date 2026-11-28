using ViajantesTurismo.Admin.Application.Branding;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>In-memory audit of accepted Branding recovery actions, keyed by request identifier.</summary>
public sealed class FakeBrandingRecoveryActionStore : IBrandingRecoveryActionStore
{
    private readonly List<BrandingRecoveryAction> _actions = [];

    /// <summary>Gets the recorded actions in the order they were accepted.</summary>
    public IReadOnlyList<BrandingRecoveryAction> Actions => _actions;

    /// <summary>Returns the recorded action with the request identifier, if any.</summary>
    public Task<BrandingRecoveryAction?> Find(Guid requestId, CancellationToken ct) =>
        Task.FromResult(_actions.Find(action => action.RequestId == requestId));

    /// <summary>Records the action.</summary>
    public Task Record(BrandingRecoveryAction action, CancellationToken ct)
    {
        _actions.Add(action);
        return Task.CompletedTask;
    }
}
