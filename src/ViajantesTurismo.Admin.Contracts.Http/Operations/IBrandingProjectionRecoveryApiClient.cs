using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Reads and runs the audited Admin Branding projection recovery through the authenticated Admin API.</summary>
public interface IBrandingProjectionRecoveryApiClient
{
    /// <summary>Reads whether the projection is recovering, the watermark it holds and any pending reseed authorization.</summary>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome<GetBrandingProjectionRecoveryDto>> Read(CancellationToken ct);

    /// <summary>Begins recovery; resending the same request is safe.</summary>
    /// <param name="request">The stable request identifier, confirmation and private reason.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> Begin(CreateBrandingProjectionRecoveryDto request, CancellationToken ct);

    /// <summary>Authorizes the reseed that ends recovery; resending the same request is safe.</summary>
    /// <param name="request">The stable request identifier, confirmation, reasons, expected watermark and reseed identity.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The Admin API outcome.</returns>
    Task<HttpOutcome> AuthorizeReseed(CreateBrandingReseedAuthorizationDto request, CancellationToken ct);
}
