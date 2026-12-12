using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>
/// Interface for interacting with the Customers API endpoints.
/// </summary>
public interface ICustomersApiClient
{
    /// <summary>Gets one page of customer overview rows.</summary>
    /// <param name="page">The one-based page number.</param>
    /// <param name="sort">The requested sort column.</param>
    /// <param name="descending">Whether the sort column is descending.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The rows and total count through the materialized response outcome.</returns>
    Task<HttpOutcome<GetCustomerPageDto>> GetCustomerPage(int page, CustomerPageSort sort, bool descending, CancellationToken ct);

    /// <summary>Searches for a bounded set of customer options.</summary>
    /// <param name="request">The name or complete customer identifier and result limit.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized search outcome.</returns>
    Task<HttpOutcome<GetCustomerOptionsDto>> SearchCustomerOptions(CustomerOptionSearchDto request, CancellationToken ct);

    /// <summary>Finds the customer IDs for a bounded set of import conflict email keys.</summary>
    /// <param name="emails">The conflict email keys, in request order.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>One ID or null per requested key, in the same order.</returns>
    Task<HttpOutcome<Guid?[]>> FindCustomerImportConflictIds(string[] emails, CancellationToken ct);

    /// <summary>
    /// Gets detailed information for a specific customer by their ID.
    /// </summary>
    /// <param name="id">The unique identifier of the customer.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized customer-details outcome, with the entity tag that the next update names.</returns>
    Task<HttpOutcome<CustomerDetailsDto>> GetCustomerById(Guid id, CancellationToken ct);

    /// <summary>
    /// Creates a new customer.
    /// </summary>
    /// <param name="dto">The customer data to create.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The outcome. When the API already has a customer with this identifier, a conflict with its location; it can differ from the request.</returns>
    Task<HttpOutcome> CreateCustomer(CreateCustomerDto dto, CancellationToken ct);

    /// <summary>
    /// Updates an existing customer when <paramref name="entityTag"/> still identifies its stored version.
    /// </summary>
    /// <param name="id">The unique identifier of the customer to update.</param>
    /// <param name="dto">The updated customer data.</param>
    /// <param name="entityTag">The entity tag from the read that the edit started from.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>
    /// The update outcome. When the customer changed after that read, nothing is stored and the outcome is an unexpected status with
    /// status 412; read the customer again.
    /// </returns>
    Task<HttpOutcome> UpdateCustomer(Guid id, UpdateCustomerDto dto, string entityTag, CancellationToken ct);

    /// <summary>
    /// Imports customers from a CSV file.
    /// </summary>
    /// <param name="fileContent">The CSV file content as read-only memory.</param>
    /// <param name="fileName">The original file name.</param>
    /// <param name="progress">Receives cumulative file bytes written to the HTTP transport, or <see langword="null"/> when the caller does not track progress.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized import outcome.</returns>
    Task<HttpOutcome<ImportResultDto>> ImportCustomers(ReadOnlyMemory<byte> fileContent, string fileName, IProgress<long>? progress, CancellationToken ct);

    /// <summary>
    /// Commits a customer import applying per-email conflict resolutions decided by the user.
    /// </summary>
    /// <param name="fileContent">The CSV file content as read-only memory.</param>
    /// <param name="fileName">The original file name.</param>
    /// <param name="conflictResolutions">Map of email address to resolution decision ("keep" or "overwrite").</param>
    /// <param name="progress">Receives cumulative file bytes written to the HTTP transport, or <see langword="null"/> when the caller does not track progress.</param>
    /// <param name="ct">Cancellation token for the request.</param>
    /// <returns>The materialized import outcome.</returns>
    Task<HttpOutcome<ImportResultDto>> CommitImportWithResolutions(ReadOnlyMemory<byte> fileContent, string fileName, IReadOnlyDictionary<string, string> conflictResolutions, IProgress<long>? progress, CancellationToken ct);
}
