using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>
/// Interface for interacting with the Tours API endpoints.
/// </summary>
public interface IToursApiClient
{
    /// <summary>Gets a bounded page of active tour summaries.</summary>
    /// <param name="page">The one-based page to request.</param>
    /// <param name="sort">The requested column.</param>
    /// <param name="descending">Whether the selected column uses descending order.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The outcome containing the requested tour summaries and total.</returns>
    Task<HttpOutcome<GetTourPageDto>> GetTourPage(int page, TourPageSort sort, bool descending, CancellationToken ct);

    /// <summary>Searches for a bounded set of active tour choices.</summary>
    /// <param name="request">The optional search text and requested result limit.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized option-search outcome.</returns>
    Task<HttpOutcome<GetTourOptionsDto>> SearchTourOptions(TourOptionSearchDto request, CancellationToken ct);

    /// <summary>
    /// Gets a specific tour by its ID.
    /// </summary>
    /// <param name="id">The unique identifier of the tour.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized tour outcome, with the entity tag that the next update names.</returns>
    Task<HttpOutcome<GetTourDto>> GetTourById(Guid id, CancellationToken ct);

    /// <summary>
    /// Creates a new tour.
    /// </summary>
    /// <param name="dto">The tour data to create.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The outcome. When the API already has a tour with this identifier, a conflict with its location; it can differ from the request.</returns>
    Task<HttpOutcome> CreateTour(CreateTourDto dto, CancellationToken ct);

    /// <summary>
    /// Updates an existing tour when <paramref name="entityTag"/> still identifies its stored version.
    /// </summary>
    /// <param name="id">The unique identifier of the tour to update.</param>
    /// <param name="dto">The updated tour data.</param>
    /// <param name="entityTag">The entity tag from the read that the edit started from.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>
    /// The update outcome. When the tour changed after that read, nothing is stored and the outcome is an unexpected status with
    /// status 412; read the tour again.
    /// </returns>
    Task<HttpOutcome> UpdateTour(Guid id, UpdateTourDto dto, string entityTag, CancellationToken ct);

    /// <summary>Reads the company-wide choices for new tours.</summary>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The settings, or the failure outcome.</returns>
    Task<HttpOutcome<GetTourSettingsDto>> GetTourSettings(CancellationToken ct);

    /// <summary>Changes the company-wide choices for new tours.</summary>
    /// <param name="settings">The settings to store.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The update outcome.</returns>
    Task<HttpOutcome> UpdateTourSettings(UpdateTourSettingsDto settings, CancellationToken ct);
}
