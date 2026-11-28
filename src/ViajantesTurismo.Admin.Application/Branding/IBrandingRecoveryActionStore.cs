namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Persists the append-only audit of accepted Admin recovery actions in the current Admin transaction.</summary>
public interface IBrandingRecoveryActionStore
{
    /// <summary>Finds the action accepted for a request identifier.</summary>
    /// <param name="requestId">The identifier the caller reuses when retrying the same request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The recorded action, or <see langword="null" /> when the identifier is unused.</returns>
    Task<BrandingRecoveryAction?> Find(Guid requestId, CancellationToken ct);

    /// <summary>Appends an accepted action and saves it with the recovery change it audits.</summary>
    /// <param name="action">The accepted action.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the audit is saved.</returns>
    Task Record(BrandingRecoveryAction action, CancellationToken ct);
}
